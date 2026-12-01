# iRacing Radar Control Centre

A Windows x64 launcher and floating radar overlay for iRacing, developed under the SilentRPM name.

## Current prototype
- WPF launcher with configurable radar range, size, opacity, and always-on-top mode.
- Floating radar overlay with front/rear traffic markers and iRacing spotter left/right occupancy indicators.
- Race-position and car-number labels for cars found in the nearby track-distance window.
- Entry-based left/right and close-car sound alerts.
- Live telemetry read through the iRacing shared-memory interface using [SVappsLAB.iRacingTelemetrySDK](https://github.com/SVappsLAB/iRacingTelemetrySDK) (Apache-2.0).

## Important positioning note
iRacing telemetry provides each car's lap-distance percentage and race position, plus a separate spotter signal for cars alongside. This prototype plots the longitudinal track-distance gap and displays left/right occupancy separately. It does not claim to know each opponent's exact lateral lane coordinate.

## Install
A Windows x64 installer is built by GitHub Actions as a self-contained deployment. The .NET SDK and Inno Setup are used only on the hosted build runner. The user does not need to install .NET, the .NET SDK, or the runtime.

## Build / release status
The installer pipeline is being verified. The first downloadable build should be treated as an early prototype until it has been tested in a live iRacing session. The radar may display a waiting status when iRacing is closed or telemetry is unavailable.
