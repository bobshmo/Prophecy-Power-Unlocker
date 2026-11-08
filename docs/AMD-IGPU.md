# AMD integrated GPU tuning

The AMD iGPU page detects integrated AMD adapters using the installed AMD driver through ADLX. It offers minimum and maximum graphics clocks, graphics voltage and power-limit adjustment when each control has valid ranges reported by the driver. Apply rechecks adapter identity and ranges. A write must match readback or the bridge attempts and verifies restoration of the previous value.

Restore AMD factory tuning resets all AMD tuning on the selected integrated adapter and requires confirmation. It can affect settings created by another AMD tuning application. The interface reports unsupported controls explicitly. Detection does not perform tuning writes.

On the tested Radeon 860M driver, all four manual tuning controls report unsupported. The page therefore permits detection and displays the limitation. No iGPU clock, voltage or power target was applied on that device.

To rebuild AmdIgpuBridge.exe, install Visual Studio C++ tools and clone AMD's ADLX SDK at the revision in native/AmdIgpu/ADLX-REVISION.txt. Run native/AmdIgpu/build.ps1 -AdlxSdkRoot <SDK checkout>, then build the .NET project normally. The AMD driver DLL is loaded from the installed system driver. Keep AmdIgpuBridge.exe beside the application executable.

AMD tuning was tested for detection on the Radeon 860M. Hardware application and restoration remain untested because the local driver exposes no manual tuning capabilities.
