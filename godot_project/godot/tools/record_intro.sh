#!/bin/sh
# Records the intro (auto-pressing "start") as PNG frames in recordings/.
# Usage (from the project folder):  sh tools/record_intro.sh
# Linux without a screen: prefix with "xvfb-run -s '-screen 0 1280x720x24'".
mkdir -p recordings
godot --path . --rendering-driver opengl3 --resolution 1280x720 \
      --write-movie recordings/frame.png --fixed-fps 30 --quit-after 270 \
      -- --autostart
