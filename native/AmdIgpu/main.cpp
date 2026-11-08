#include "SDK/ADLXHelper/Windows/Cpp/ADLXHelper.h"
#include "SDK/Include/IGPUTuning.h"
#include "SDK/Include/IPerformanceMonitoring.h"
#include "SDK/Include/IGPUManualGFXTuning.h"
#include "SDK/Include/IGPUManualPowerTuning.h"
#include <Windows.h>
#include <iostream>
#include <string>
#include <stdexcept>
#include <functional>
using namespace adlx;

void check(ADLX_RESULT result) {
    if (ADLX_FAILED(result)) throw std::runtime_error("ADLX status " + std::to_string(result));
}
std::string quoted(const char* text) {
    std::string out = "\"";
    for (unsigned char c : std::string(text ? text : "")) {
        if (c == '"' || c == '\\') out += '\\';
        if (c >= 32) out += c;
    }
    return out + "\"";
}
struct Control {
    std::string key;
    ADLX_IntRange range{};
    int value = 0;
    bool supported = false;
    std::function<ADLX_RESULT(int)> set;
    std::function<ADLX_RESULT(int*)> get;
};
void emit(const Control& c) {
    std::cout << quoted(c.key.c_str()) << ":{\"supported\":" << (c.supported ? "true" : "false")
        << ",\"value\":" << c.value << ",\"minimum\":" << c.range.minValue
        << ",\"maximum\":" << c.range.maxValue << ",\"step\":" << c.range.step << "}";
}
int main(int argc, char** argv) {
    try {
        HANDLE mutex = CreateMutexW(nullptr, FALSE, L"Global\\ProphecyAmdIgpuTuning");
        if (!mutex) throw std::runtime_error("Cannot open AMD tuning lock");
        struct Guard {
            HANDLE handle;
            bool held = false;
            ~Guard() { if (held) ReleaseMutex(handle); CloseHandle(handle); }
        } guard{mutex};
        DWORD wait = WaitForSingleObject(mutex, 30000);
        if (wait != WAIT_OBJECT_0 && wait != WAIT_ABANDONED)
            throw std::runtime_error("Another AMD tuning operation is still running");
        guard.held = true;
        SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32);
        ADLXHelper helper;
        check(helper.Initialize());
        IADLXGPUListPtr gpus;
        check(helper.GetSystemServices()->GetGPUs(&gpus));
        IADLXGPUTuningServicesPtr tuning;
        check(helper.GetSystemServices()->GetGPUTuningServices(&tuning));
        const std::string action = argc > 1 ? argv[1] : "scan";
        if (action != "scan" && action != "set" && action != "restore")
            throw std::runtime_error("Unknown operation");
        if ((action == "set" && argc != 5) || (action == "restore" && argc != 3))
            throw std::runtime_error("Invalid operation arguments");
        int wanted = action == "scan" ? 0 : std::stoi(argv[2]);
        if (action == "scan") std::cout << "{\"adapters\":[";
        bool first = true, found = false;
        for (unsigned i = 0; i < gpus->Size(); ++i) {
            IADLXGPUPtr gpu;
            check(gpus->At(i, &gpu));
            ADLX_GPU_TYPE type;
            check(gpu->Type(&type));
            if (type != GPUTYPE_INTEGRATED) continue;
            int id;
            const char* name;
            check(gpu->UniqueId(&id));
            check(gpu->Name(&name));
            if (action != "scan" && id != wanted) continue;
            found = true;
            Control controls[4];
            controls[0].key="minClock"; controls[1].key="maxClock";
            controls[2].key="voltage"; controls[3].key="power";
            adlx_bool gfxSupported = false, powerSupported = false;
            IADLXInterfacePtr gfxInterface;
            IADLXManualGraphicsTuning2Ptr gfx;
            IADLXManualPowerTuningPtr power; IADLXInterfacePtr powerInterface;
            if (ADLX_SUCCEEDED(tuning->IsSupportedManualGFXTuning(gpu,&gfxSupported)) && gfxSupported &&
                ADLX_SUCCEEDED(tuning->GetManualGFXTuning(gpu,&gfxInterface))) {
                gfx = IADLXManualGraphicsTuning2Ptr(gfxInterface);
            }
            if (gfx) {
                controls[0].get=[&](int* v){return gfx->GetGPUMinFrequency(v);};
                controls[0].set=[&](int v){return gfx->SetGPUMinFrequency(v);};
                controls[1].get=[&](int* v){return gfx->GetGPUMaxFrequency(v);};
                controls[1].set=[&](int v){return gfx->SetGPUMaxFrequency(v);};
                controls[2].get=[&](int* v){return gfx->GetGPUVoltage(v);};
                controls[2].set=[&](int v){return gfx->SetGPUVoltage(v);};
                controls[0].supported=ADLX_SUCCEEDED(gfx->GetGPUMinFrequencyRange(&controls[0].range)) &&
                    ADLX_SUCCEEDED(controls[0].get(&controls[0].value));
                controls[1].supported=ADLX_SUCCEEDED(gfx->GetGPUMaxFrequencyRange(&controls[1].range)) &&
                    ADLX_SUCCEEDED(controls[1].get(&controls[1].value));
                controls[2].supported=ADLX_SUCCEEDED(gfx->GetGPUVoltageRange(&controls[2].range)) &&
                    ADLX_SUCCEEDED(controls[2].get(&controls[2].value));
            }
            if (ADLX_SUCCEEDED(tuning->IsSupportedManualPowerTuning(gpu,&powerSupported)) && powerSupported &&
                ADLX_SUCCEEDED(tuning->GetManualPowerTuning(gpu,&powerInterface))) {
                power = IADLXManualPowerTuningPtr(powerInterface);
                if (!power) throw std::runtime_error("AMD power interface unavailable");
                controls[3].get=[&](int* v){return power->GetPowerLimit(v);};
                controls[3].set=[&](int v){return power->SetPowerLimit(v);};
                controls[3].supported=ADLX_SUCCEEDED(power->GetPowerLimitRange(&controls[3].range)) &&
                    ADLX_SUCCEEDED(controls[3].get(&controls[3].value));
            }
            if (action == "restore") {
                check(tuning->ResetToFactory(gpu));
                std::cout << "{\"success\":true,\"message\":\"AMD factory reset accepted. Refresh to read current values.\"}";
                return 0;
            }
            if (action == "set") {
                std::string key=argv[3];
                int value=std::stoi(argv[4]);
                for (auto& c : controls) if(c.key==key) {
                    if(!c.supported) throw std::runtime_error("Control unsupported by this AMD driver");
                    if(c.range.step<=0 || value<c.range.minValue || value>c.range.maxValue ||
                       (value-c.range.minValue)%c.range.step!=0)
                        throw std::runtime_error("Value outside AMD reported range");
                    if(key=="minClock" && controls[1].supported && value>controls[1].value)
                        throw std::runtime_error("Minimum clock exceeds current maximum");
                    if(key=="maxClock" && controls[0].supported && value<controls[0].value)
                        throw std::runtime_error("Maximum clock is below current minimum");
                    auto rc=c.set(value);
                    int actual=0;
                    if(ADLX_FAILED(rc) || ADLX_FAILED(c.get(&actual)) || actual!=value) {
                        auto rollback=c.set(c.value);
                        int restored=0;
                        bool verified=ADLX_SUCCEEDED(rollback) && ADLX_SUCCEEDED(c.get(&restored)) && restored==c.value;
                        throw std::runtime_error(verified ? "AMD write/readback failed. Previous value restored." :
                            "AMD write/readback failed. Previous value restoration could not be verified.");
                    }
                    std::cout << "{\"success\":true,\"message\":\"AMD tuning applied and readback verified.\"}";
                    return 0;
                }
                throw std::runtime_error("Unknown control");
            }
            if(!first) std::cout << ",";
            first=false;
                        IADLXPerformanceMonitoringServicesPtr monitoring;
            IADLXGPUMetricsPtr metrics;
            int clock = 0, voltage = 0;
            double watts = 0;
            bool clockValid = false, voltageValid = false, powerValid = false;
            if (ADLX_SUCCEEDED(helper.GetSystemServices()->GetPerformanceMonitoringServices(&monitoring)) &&
                ADLX_SUCCEEDED(monitoring->GetCurrentGPUMetrics(gpu, &metrics))) {
                clockValid = ADLX_SUCCEEDED(metrics->GPUClockSpeed(&clock));
                voltageValid = ADLX_SUCCEEDED(metrics->GPUVoltage(&voltage));
                powerValid = ADLX_SUCCEEDED(metrics->GPUPower(&watts));
            }
            std::cout << "{\"id\":" << id << ",\"name\":" << quoted(name)
                << ",\"clockMHz\":" << (clockValid ? std::to_string(clock) : "null")
                << ",\"voltageMv\":" << (voltageValid ? std::to_string(voltage) : "null")
                << ",\"powerW\":" << (powerValid ? std::to_string(watts) : "null")
                << ",\"controls\":{";
            for(int c=0;c<4;c++){if(c)std::cout<<",";emit(controls[c]);}
            std::cout << "}}";
        }
        if(action=="scan"){std::cout << "]}";return 0;}
        if(!found) throw std::runtime_error("Selected integrated AMD adapter is no longer available");
    } catch(const std::exception& e) {
        std::cerr << e.what();
        return 1;
    }
    return 0;
}
