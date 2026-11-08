# AMD integrated GPU tuning

The AMD iGPU page detects integrated AMD adapters using the installed AMD driver through ADLX. It offers minimum and maximum graphics clocks, graphics voltage and power-limit adjustment when each control has valid ranges reported by the driver. Apply rechecks adapter identity and ranges. A write must match readback or the bridge attempts and verifies restoration of the previous value.

Restore AMD factory tuning resets all AMD tuning on the selected integrated adapter and requires confirmation. It can affect settings created by another AMD tuning application. The interface reports unsupported controls explicitly. Detection does not perform tuning writes.

On the tested Radeon 860M driver, all four manual tuning controls report unsupported. The page therefore permits detection and displays the limitation. No iGPU clock, voltage or power target was applied on that device.

To rebuild AmdIgpuBridge.exe, install Visual Studio C++ tools and clone AMD's ADLX SDK at the revision in native/AmdIgpu/ADLX-REVISION.txt. Run native/AmdIgpu/build.ps1 -AdlxSdkRoot <SDK checkout>, then build the .NET project normally. The AMD driver DLL is loaded from the installed system driver. Keep AmdIgpuBridge.exe beside the application executable.

AMD tuning was tested for detection on the Radeon 860M. Hardware application and restoration remain untested because the local driver exposes no manual tuning capabilities.

## Experimental Krackan SMU clock request

The AMD page also includes a separate SMU GFX-clock request for AMD family 26 model 96. It uses the installed PawnIO driver through the bundled OmenCore transport. It sends one PSMU 0x89 request using the Krackan mailbox addresses shared by UXTU and RyzenAdj. It does not send UXTU's alternative 0x1C command.

On the tested Ryzen AI 7 350 / Radeon 860M, the 800 MHz request returned OK and independent ADLX measurements converged through 809, 801 and 800 MHz, with the final three samples at 800 MHz. A subsequent zero request returned OK and a later reading was 504 MHz. Full factory-policy restoration by zero remains unverified. Restart Windows after experimentation to reinitialize firmware policy.

The editor's 400–1600 MHz interval and 25 MHz step are application test bounds. Only 800 MHz was tested in this investigation. Values are not automatically saved or reapplied on startup. Firmware acceptance and live telemetry are reported separately.

The iGPU Curve Optimizer neutral request PSMU 0xB7 with argument zero returned CmdRejectedPrereq. The negative test was skipped. No Curve Optimizer control is enabled on the basis of that result.

The original ADLX manual tuning controls remain unsupported on this driver. The SMU clock path is independent of those ADLX capabilities.
