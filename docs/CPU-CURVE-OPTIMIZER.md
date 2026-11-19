# CPU Curve Optimizer

CPU / HP includes an all-core CPU Curve Optimizer control for AMD Krackan Point family26/model96. It accepts -30 to +30 CO steps. These are encoded firmware curve steps, not millivolts. Negative settings require stability testing.

The control uses MP1 command0x4C with the exact Krackan mailbox address mapping shared by current RyzenAdj and UXTU. PawnIO and administrator access are required. The application reports the returned SMU status. Firmware readback of the configured CO value is unavailable, so acceptance does not establish retention or stability.

Restore CPU CO sends zero. CPU / HP Restore Defaults also includes CPU CO zero after a successful request in the current session. CO is not automatically applied or saved for startup. Unsupported CPU families have the control disabled.

Hardware-free tests cover signed20-bit encoding and bounds. The local firmware rejected the tested CPU CO paths, as detailed below. No nonzero CPU CO was applied while investigating the Fortnite GPU crashes.

Source references:
- https://github.com/FlyGoat/RyzenAdj/blob/5775fc3e6dbb25c7030ee2d100a1bdd6e8bf2d0a/lib/api.c
- https://github.com/JamesCJ60/Universal-x86-Tuning-Utility/blob/0229d720277b3263e86ea076bba62ebd5f775194/Universal%20x86%20Tuning%20Utility/Scripts/AMD%20Backend/RyzenSmu.cs

## Local firmware test

The neutral all-core request returned Failed through MP1 0x4C and PSMU 0x5D. Neutral per-core-zero requests also returned Failed through MP1 0x4B and PSMU 0x53. The PSMU0xE1 capability query returned OK with zero-filled arguments, whose interpretation is not established here.

The UI therefore requires the explicit Test / restore CPU CO (0) action to succeed before enabling the offset editor and Apply. On the tested laptop this neutral test is rejected and the offset editor remains disabled. No nonzero CPU CO was written. A different firmware may accept the same documented path, but runtime acceptance must be checked.

CPU / HP Restore Defaults attempts CPU CO zero after a successful CO request in the current app session. Use the explicit zero action to test or restore a supported configuration after reopening the app. Firmware CO readback is unavailable.

## Direct comparison with the downloaded UXTU backend

The downloaded Universal x86 Tuning Utility assembly identifies as26.0.4.0, SHA2563DD3E4EA04D53189563831204BF72A3794856B1E3DE8F0707CE183BBAB4E943F. A private diagnostic helper loaded that assembly's own PawnIo and RyzenSMU transport with its bundled signed RyzenSMU.bin. It did not run the UXTU application startup routine.

UXTU's own transport returned these results for the same neutral requests:
- PSMU0xE1 options query returned OK, raw response register0x01, all output arguments zero.
- MP10x4C all-core CO zero returned FAILED, raw response register0xFF. The message register read back0x4C.
- PSMU0x5D all-core CO zero returned FAILED, raw response register0xFF. The message register read back0x5D.

The matching message registers and successful raw reads establish that the requests reached the firmware rather than failing only in Prophecy's transport. This comparison only tested neutral zero. It does not establish every nonzero request's outcome or the underlying firmware policy responsible for rejection.

Targeted decompilation of the downloaded SMUCommands.applySettings shows that it discards returned SendMp1/SendRsmu statuses, dispatches duplicate mappings concurrently with shared arguments, and waits for task completion. The translator catches command exceptions. Consequently, remembered UI values alone are not proof that CO applied.

Current upstream UXTU source has improved sequential alternatives and fresh argument copies. Prophecy uses the same all-core command pair, mailbox addresses and signed20-bit encoding. The upstream Krackan CO path has no automatic enable-OC or feature-mask preamble. The separate manual-OC enable setting excludes Krackan and occurs later in preset command construction.

Private runtime evidence is retained in work/uxtu-native-backend-co-comparison.json. No nonzero CPU CO was applied by this investigation.
