# iRacing-Radar-Control-Centre

{
  "path": "/connector_76869538009648d5b282a4bb21c3d157/link_6b0f11ca149481918bbb215a9122cf96/update_file",
  "args": {
    "repository_full_name": "SilentRPM/iRacing-Radar-Control-Centre",
    "path": "README.md",
    "sha": "d8e43bc32ce74c4924f8ee286e1d69678e6b0a76",
    "message": "Document project goals and build process",
    "content": "# iRacing Radar Control Centre\n\nA Windows desktop launcher and floating radar overlay for iRacing.\n\n## Goal\nShow nearby cars relative to the player's car, including cars alongside, with race-position labels and configurable proximity alerts.\n\n## Build\nGitHub Actions builds a self-contained Windows x64 application and packages it in a Windows installer. The end user does not need to install the .NET SDK or .NET runtime.\n\n## Current development status\nThis repository contains the initial desktop application shell and installer pipeline. Live iRacing telemetry, opponent-relative positioning, and proximity alerts still need to be integrated and validated in-session. The radar preview is illustrative until that work is complete.\n\n## Planned features\n- Separate launcher/settings window and floating radar\n- Movable, always-on-top radar overlay\n- Nearby-car indicators, including left/right/alongside positions\n- Race-position labels\n- Adjustable radar range, size, and transparency\n- Proximity alerts with independent left/right controls\n- Standalone Windows x64 installer\n"
  }
}
