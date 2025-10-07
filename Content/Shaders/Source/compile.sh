for filename in *.vert.hlsl; do
    if [ -f "$filename" ]; then
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/SPIRV/${filename/.hlsl/.spv}"
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/MSL/${filename/.hlsl/.msl}"
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/DXIL/${filename/.hlsl/.dxil}"
    fi
done

for filename in *.frag.hlsl; do
    if [ -f "$filename" ]; then
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/SPIRV/${filename/.hlsl/.spv}"
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/MSL/${filename/.hlsl/.msl}"
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/DXIL/${filename/.hlsl/.dxil}"
    fi
done

for filename in *.comp.hlsl; do
    if [ -f "$filename" ]; then
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/SPIRV/${filename/.hlsl/.spv}"
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/MSL/${filename/.hlsl/.msl}"
        ./SDL3_shadercross-3.0.0-linux-x64/bin/shadercross "$filename" -o "../Compiled/DXIL/${filename/.hlsl/.dxil}"
    fi
done
