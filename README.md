# iRacing Radar Control Centre

A Windows desktop launcher and floating radar overlay for iRacing.

## Goal
Show nearby cars relative to the player's car, including cars alongside, with race-position labels and configurable proximity alerts.

## Build
GitHub Actions builds a self-contained Windows x64 application and packages it in a Windows installer. The end user does not need to install the .NET SDK or .NET runtime.

## Current development status
This repository contains the initial desktop application shell. Live iRacing telemetry, opponent-relative positioning, and proximity alerts still need to be integrated and validated in-session. The radar preview is illustrative until that work is complete.

## Planned features
- Separate launcher/settings window and floating radar
- Movable, always-on-top radar overlay
- Nearby-car indicators, including left/right/alongside positions
- Race-position labels
- Adjustable radar range, size, and transparency
- Proximity alerts with independent left/right controls
- Standalone Windows x64 installer
