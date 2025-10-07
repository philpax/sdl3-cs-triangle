#!/bin/bash

# Set up cleanup trap to remove downloaded files on any exit
cleanup() {
    echo "Cleaning up downloaded files..."
    rm -f SDL3_shadercross-linux-x64.zip
    rm -f SDL3_shadercross-3.0.0-linux-x64.tar.gz
}

trap cleanup EXIT

# Download SDL3 shadercross tool
echo "Downloading SDL3_shadercross-linux-x64.zip..."
wget -O SDL3_shadercross-linux-x64.zip "https://nightly.link/libsdl-org/SDL_shadercross/workflows/main/main/SDL3_shadercross-linux-x64.zip"

# Check if download was successful
if [ $? -eq 0 ]; then
    echo "Download successful!"
else
    echo "Download failed!"
    exit 1
fi

# Unzip the downloaded file
echo "Unzipping SDL3_shadercross-linux-x64.zip..."
unzip SDL3_shadercross-linux-x64.zip

# Check if unzip was successful
if [ $? -eq 0 ]; then
    echo "Unzip successful!"
else
    echo "Unzip failed!"
    exit 1
fi

# Extract the tar.gz file
echo "Extracting SDL3_shadercross-3.0.0-linux-x64.tar.gz..."
tar -xzf SDL3_shadercross-3.0.0-linux-x64.tar.gz

# Check if tar extraction was successful
if [ $? -eq 0 ]; then
    echo "Extraction successful!"
    echo "SDL3 shadercross tool is ready to use."
else
    echo "Tar extraction failed!"
    exit 1
fi
