#!/bin/bash
./farmageddon/build.sh
docker build --no-cache -t stardew-valley:latest .
