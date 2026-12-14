# 1.3.0

- Compatibility fixes through compat.4: monolithic NVAPI loading, localized autostart removal, telemetry validation/fallbacks, and read-only transport validation without an active F7 request.
- RTX 4050 VBIOS 95.07.1C.00.18: resolve its 115 W default / 140 W maximum with device-matched ROM mirror checks. Existing reviewed HP 120 W variant retained.
- HP Graphics/MUX detection and explicit Hybrid/Discrete switching; restart required. No startup mode writes.
- Isolated NVIDIA restart helper: PPU exits before device restart. Correct reboot-required exit-code handling and null-safe power refresh.
- AMD iGPU controls and firmware-gated CPU Curve Optimizer; CPU inputs allow up to 80 W. Firmware may reject controls or enforce lower limits. No private benchmark presets or personal tuning profiles included.

Compat.5 excluded: no dynamic driver ABI discovery, no legacy 5xx packet-size/offset/source mapping. Driver transport and read-only validation use the compat.4 fixed packet implementation. Do not assume 595.71 compatibility from earlier testing builds.

Validation: Release build and hardware-free self-tests. Supplied RTX 4050 ROM verified offline. No new loaded-power, hardware MUX, or restart-crash verification is claimed.
