# CPU Curve Optimizer

CPU / HP includes an all-core CPU Curve Optimizer control for AMD Krackan Point family26/model96. It accepts -30 to +30 CO steps. These are encoded firmware curve steps, not millivolts. Negative settings require stability testing.

The control uses MP1 command0x4C with the exact Krackan mailbox address mapping shared by current RyzenAdj and UXTU. PawnIO and administrator access are required. The application reports the returned SMU status. Firmware readback of the configured CO value is unavailable, so acceptance does not establish retention or stability.

Restore CPU CO sends zero. CPU / HP Restore Defaults also includes CPU CO zero on the supported processor. CO is not automatically applied or saved for startup. Unsupported CPU families have the control disabled.

Hardware-free tests cover signed20-bit encoding and bounds. Firmware acceptance of this new CPU CO path remains untested in this build. No nonzero CPU CO was applied while investigating the Fortnite GPU crashes.

Source references:
- https://github.com/FlyGoat/RyzenAdj/blob/5775fc3e6dbb25c7030ee2d100a1bdd6e8bf2d0a/lib/api.c
- https://github.com/JamesCJ60/Universal-x86-Tuning-Utility/blob/0229d720277b3263e86ea076bba62ebd5f775194/Universal%20x86%20Tuning%20Utility/Scripts/AMD%20Backend/RyzenSmu.cs
