# AMD iGPU control investigation

REA identified the downloaded Universal x86 Tuning Utility assembly as version 26.0.4.0. Artifact evidence ev_5d7a26ce5ab3159d08b3da0cc99cc075da266ab284835a4f33c86ee00a1942dc. Member query ev_9ba074b9649b524f91088bccffe64abb4c507b42e197a0e403f502c83864d56f exceeded REA's metadata representation budget and provided no member evidence. Targeted ILSpy decompilation was used for Family, RyzenSmu.Addresses, SMUCommands and the settings dispatcher.

The downloaded assembly detects family26/model96 as KrackanPoint. It places gfx-clk at two PSMU command IDs and dispatches matching entries concurrently with a shared argument array. Current upstream uses sequential alternatives with copied arguments. Neither implementation establishes a factory range or complete reset semantics for this GPU.

Independent implementation references:
- UXTU revision 0229d720277b3263e86ea076bba62ebd5f775194, https://github.com/JamesCJ60/Universal-x86-Tuning-Utility
- RyzenAdj revision 5775fc3e6dbb25c7030ee2d100a1bdd6e8bf2d0a, https://github.com/FlyGoat/RyzenAdj
- Installed OmenCore.dll SHA256 0A114C349C0A69FF9EC4F707C5ADBC28355100CE41343C637994356B1B75D80F supplies the PawnIO SMU transport. Its process-wide PCI mutex serializes mailbox access.

RyzenAdj annotates Krackan GFX clock as a debug addition. The older min/max GFX clock commands are not mapped for Krackan. Its graphics PM-table clock decoder also lacks a Krackan case. Dragon/FireRange getters and Strix PM-table offsets were not reused.

Observed controlled test:
1. Before the write, ADLX reported graphics clock 929 MHz.
2. iGPU CO neutral command 0xB7 / argument0 returned CmdRejectedPrereq. No negative CO was sent.
3. GFX clock command0x89 / argument800 returned OK. Five independent ADLX clock samples were 809, 801, 800, 800, 800 MHz.
4. Command0x89 / argument0 returned OK. A subsequent ADLX clock sample was 504 MHz.
5. No causal CPU/dGPU performance benefit or lower total energy consumption has been established by this test. Zero-request factory restoration remains unverified.

The experimental UI is restricted by AMD vendor CPUID and family26/model96. Application bounds are 400–1600 MHz, not discovered firmware limits. Only800 MHz has runtime confirmation. The UI exposes driver clock readings separately and does not autoapply on startup.

## Combined-load comparison, 2026-11-08

A post-restart baseline was compared with fixed 600, 800 and 1000 MHz iGPU requests while CPU-Z stress and FurMark ran together. Each frame capture lasted45 seconds and CPU sensor capture lasted60 seconds. Fixed-request telemetry matched each requested clock. This benchmark measured FurMark presentations and CPU effective clocks. CPU-Z benchmark scores were not recorded.

| Request | Rendered FPS | Slowest1% average FPS | Average CPU effective MHz |
| --- | ---: | ---: | ---: |
| Factory, after restart |128.69|43.95|2857|
|600 MHz|128.56|42.09|2937|
|800 MHz|128.14|37.40|3009|
|1000 MHz|128.58|39.51|2989|

The single runs show no meaningful average-FPS improvement from fixed clocks. The factory run had the strongest frame-time lows. CPU effective clocks increased slightly, but this does not establish a CPU throughput or Fortnite performance gain. GPU temperatures averaged85–86 C and peaks reached87–88 C. Thermal and run-to-run variability remain limitations.

A zero request followed by another loaded capture returned127.71 FPS,40.49 slowest1% FPS, and ADLX reported0 MHz for the iGPU throughout. This does not validate factory restoration. The zero-request button was removed from the experimental UI and Windows restart remains the restore procedure.
