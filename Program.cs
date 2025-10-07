using System.Runtime.InteropServices;

using SDL3;

if (!SDL.Init(SDL.InitFlags.Video))
{
    SDL.LogError(SDL.LogCategory.System, $"SDL could not initialize: {SDL.GetError()}");
    return;
}

// Create GPU device and window
var gpuDevice = SDL.CreateGPUDevice(
    SDL.GPUShaderFormat.SPIRV | SDL.GPUShaderFormat.DXIL | SDL.GPUShaderFormat.MSL,
    true,
    null);

if (gpuDevice == IntPtr.Zero)
{
    SDL.LogError(SDL.LogCategory.GPU, "GPUCreateDevice failed");
    return;
}

var window = SDL.CreateWindow("Triangle MSAA", 640, 480, 0);
if (window == IntPtr.Zero)
{
    SDL.LogError(SDL.LogCategory.Video, $"CreateWindow failed: {SDL.GetError()}");
    SDL.DestroyGPUDevice(gpuDevice);
    SDL.Quit();
    return;
}

if (!SDL.ClaimWindowForGPUDevice(gpuDevice, window))
{
    SDL.LogError(SDL.LogCategory.GPU, "GPUClaimWindow failed");
    SDL.DestroyWindow(window);
    SDL.DestroyGPUDevice(gpuDevice);
    SDL.Quit();
    return;
}

// Initialize resources
var pipelines = new IntPtr[4];
var msaaRenderTextures = new IntPtr[4];
IntPtr resolveTexture = IntPtr.Zero;
int sampleCounts = 0;
int currentSampleCount = 0;

// Load shaders
var vertexShader = LoadShader(gpuDevice, "RawTriangle.vert", 0, 0, 0, 0);
if (vertexShader == IntPtr.Zero)
{
    SDL.LogError(SDL.LogCategory.GPU, "Failed to create vertex shader!");
    Cleanup();
    return;
}

var fragmentShader = LoadShader(gpuDevice, "SolidColor.frag", 0, 0, 0, 0);
if (fragmentShader == IntPtr.Zero)
{
    SDL.LogError(SDL.LogCategory.GPU, "Failed to create fragment shader!");
    SDL.ReleaseGPUShader(gpuDevice, vertexShader);
    Cleanup();
    return;
}

// Get render target format
var rtFormat = SDL.GetGPUSwapchainTextureFormat(gpuDevice, window);

// Create pipelines for different sample counts
var pipelineCreateInfo = new SDL.GPUGraphicsPipelineCreateInfo
{
    VertexShader = vertexShader,
    FragmentShader = fragmentShader,
    PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
    TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo
    {
        NumColorTargets = 1,
        ColorTargetDescriptions = Marshal.AllocHGlobal(Marshal.SizeOf<SDL.GPUColorTargetDescription>())
    }
};

unsafe
{
    var colorTargetDesc = new SDL.GPUColorTargetDescription
    {
        Format = rtFormat
    };
    Marshal.StructureToPtr(colorTargetDesc, pipelineCreateInfo.TargetInfo.ColorTargetDescriptions, false);
}

for (int i = 0; i < 4; i++)
{
    var sampleCount = (SDL.GPUSampleCount)i;
    if (!SDL.GPUTextureSupportsSampleCount(gpuDevice, rtFormat, sampleCount))
    {
        SDL.Log($"Sample count {1 << i} not supported");
        continue;
    }

    pipelineCreateInfo.MultisampleState.SampleCount = sampleCount;
    pipelines[sampleCounts] = SDL.CreateGPUGraphicsPipeline(gpuDevice, pipelineCreateInfo);
    if (pipelines[sampleCounts] == IntPtr.Zero)
    {
        SDL.LogError(SDL.LogCategory.GPU, "Failed to create pipeline!");
        Marshal.FreeHGlobal(pipelineCreateInfo.TargetInfo.ColorTargetDescriptions);
        SDL.ReleaseGPUShader(gpuDevice, vertexShader);
        SDL.ReleaseGPUShader(gpuDevice, fragmentShader);
        Cleanup();
        return;
    }

    // Create render target textures
    var textureCreateInfo = new SDL.GPUTextureCreateInfo
    {
        Type = SDL.GPUTextureType.Texturetype2D,
        Width = 640,
        Height = 480,
        LayerCountOrDepth = 1,
        NumLevels = 1,
        Format = rtFormat,
        Usage = SDL.GPUTextureUsageFlags.ColorTarget,
        SampleCount = sampleCount
    };

    if (sampleCount == SDL.GPUSampleCount.SampleCount1)
    {
        textureCreateInfo.Usage |= SDL.GPUTextureUsageFlags.Sampler;
    }

    msaaRenderTextures[sampleCounts] = SDL.CreateGPUTexture(gpuDevice, textureCreateInfo);
    if (msaaRenderTextures[sampleCounts] == IntPtr.Zero)
    {
        SDL.LogError(SDL.LogCategory.GPU, "Failed to create MSAA render target texture!");
        SDL.ReleaseGPUGraphicsPipeline(gpuDevice, pipelines[sampleCounts]);
    }
    else
    {
        sampleCounts++;
    }
}

Marshal.FreeHGlobal(pipelineCreateInfo.TargetInfo.ColorTargetDescriptions);

// Create resolve texture
resolveTexture = SDL.CreateGPUTexture(gpuDevice, new SDL.GPUTextureCreateInfo
{
    Type = SDL.GPUTextureType.Texturetype2D,
    Width = 640,
    Height = 480,
    LayerCountOrDepth = 1,
    NumLevels = 1,
    Format = rtFormat,
    Usage = SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler
});

// Clean up shader resources
SDL.ReleaseGPUShader(gpuDevice, vertexShader);
SDL.ReleaseGPUShader(gpuDevice, fragmentShader);

SDL.Log("Press Left/Right to cycle between sample counts");
SDL.Log($"Current sample count: {1 << currentSampleCount}");

// Main loop
bool running = true;
while (running)
{
    // Handle events
    while (SDL.PollEvent(out var evt))
    {
        if (evt.Type == (uint)SDL.EventType.Quit || evt.Type == (uint)SDL.EventType.WindowCloseRequested)
        {
            running = false;
        }
        else if (evt.Type == (uint)SDL.EventType.KeyDown)
        {
            if (evt.Key.Key == SDL.Keycode.Left)
            {
                currentSampleCount--;
                if (currentSampleCount < 0)
                {
                    currentSampleCount = sampleCounts - 1;
                }
                SDL.Log($"Current sample count: {1 << currentSampleCount}");
            }
            else if (evt.Key.Key == SDL.Keycode.Right)
            {
                currentSampleCount = (currentSampleCount + 1) % sampleCounts;
                SDL.Log($"Current sample count: {1 << currentSampleCount}");
            }
        }
    }

    // Render
    var commandBuffer = SDL.AcquireGPUCommandBuffer(gpuDevice);
    if (commandBuffer == IntPtr.Zero)
    {
        SDL.LogError(SDL.LogCategory.GPU, $"AcquireGPUCommandBuffer failed: {SDL.GetError()}");
        break;
    }

    if (!SDL.WaitAndAcquireGPUSwapchainTexture(commandBuffer, window, out var swapchainTexture, out var w, out var h))
    {
        SDL.LogError(SDL.LogCategory.GPU, $"WaitAndAcquireGPUSwapchainTexture failed: {SDL.GetError()}");
        break;
    }

    if (swapchainTexture != IntPtr.Zero)
    {
        var colorTargetInfo = new SDL.GPUColorTargetInfo
        {
            Texture = msaaRenderTextures[currentSampleCount],
            ClearColor = new SDL.FColor { R = 1.0f, G = 1.0f, B = 1.0f, A = 1.0f },
            LoadOp = SDL.GPULoadOp.Clear
        };

        if (currentSampleCount == 0) // SDL_GPU_SAMPLECOUNT_1
        {
            colorTargetInfo.StoreOp = SDL.GPUStoreOp.Store;
        }
        else
        {
            colorTargetInfo.StoreOp = SDL.GPUStoreOp.Resolve;
            colorTargetInfo.ResolveTexture = resolveTexture;
        }

        var colorTargetPtr = SDL.StructureToPointer<SDL.GPUColorTargetInfo>(colorTargetInfo);
        var renderPass = SDL.BeginGPURenderPass(commandBuffer, colorTargetPtr, 1, IntPtr.Zero);
        Marshal.FreeHGlobal(colorTargetPtr);

        SDL.BindGPUGraphicsPipeline(renderPass, pipelines[currentSampleCount]);
        SDL.DrawGPUPrimitives(renderPass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(renderPass);

        // Blit to swapchain
        var blitSourceTexture = colorTargetInfo.ResolveTexture != IntPtr.Zero ? colorTargetInfo.ResolveTexture : colorTargetInfo.Texture;
        var blitInfo = new SDL.GPUBlitInfo
        {
            Source = new SDL.GPUBlitRegion
            {
                Texture = blitSourceTexture,
                X = 160,
                W = 320,
                H = 240
            },
            Destination = new SDL.GPUBlitRegion
            {
                Texture = swapchainTexture,
                W = w,
                H = h
            },
            LoadOp = SDL.GPULoadOp.DontCare,
            Filter = SDL.GPUFilter.Linear
        };
        SDL.BlitGPUTexture(commandBuffer, blitInfo);
    }

    SDL.SubmitGPUCommandBuffer(commandBuffer);
}

Cleanup();

SDL.Quit();

void Cleanup()
{
    for (int i = 0; i < sampleCounts; i++)
    {
        if (pipelines[i] != IntPtr.Zero)
            SDL.ReleaseGPUGraphicsPipeline(gpuDevice, pipelines[i]);
        if (msaaRenderTextures[i] != IntPtr.Zero)
            SDL.ReleaseGPUTexture(gpuDevice, msaaRenderTextures[i]);
    }
    if (resolveTexture != IntPtr.Zero)
        SDL.ReleaseGPUTexture(gpuDevice, resolveTexture);

    SDL.ReleaseWindowFromGPUDevice(gpuDevice, window);
    SDL.DestroyWindow(window);
    SDL.DestroyGPUDevice(gpuDevice);
}

IntPtr LoadShader(IntPtr device, string shaderFilename, uint samplerCount, uint uniformBufferCount, uint storageBufferCount, uint storageTextureCount)
{
    // Auto-detect shader stage from filename
    SDL.GPUShaderStage stage;
    if (shaderFilename.Contains(".vert"))
    {
        stage = SDL.GPUShaderStage.Vertex;
    }
    else if (shaderFilename.Contains(".frag"))
    {
        stage = SDL.GPUShaderStage.Fragment;
    }
    else
    {
        SDL.LogError(SDL.LogCategory.GPU, "Invalid shader stage!");
        return IntPtr.Zero;
    }

    var backendFormats = SDL.GetGPUShaderFormats(device);
    SDL.GPUShaderFormat format = SDL.GPUShaderFormat.Invalid;
    string entrypoint;
    string fullPath;

    if ((backendFormats & SDL.GPUShaderFormat.SPIRV) != 0)
    {
        fullPath = $"Content/Shaders/Compiled/SPIRV/{shaderFilename}.spv";
        format = SDL.GPUShaderFormat.SPIRV;
        entrypoint = "main";
    }
    else if ((backendFormats & SDL.GPUShaderFormat.MSL) != 0)
    {
        fullPath = $"Content/Shaders/Compiled/MSL/{shaderFilename}.msl";
        format = SDL.GPUShaderFormat.MSL;
        entrypoint = "main0";
    }
    else if ((backendFormats & SDL.GPUShaderFormat.DXIL) != 0)
    {
        fullPath = $"Content/Shaders/Compiled/DXIL/{shaderFilename}.dxil";
        format = SDL.GPUShaderFormat.DXIL;
        entrypoint = "main";
    }
    else
    {
        SDL.LogError(SDL.LogCategory.GPU, "Unrecognized backend shader format!");
        return IntPtr.Zero;
    }

    if (!File.Exists(fullPath))
    {
        SDL.LogError(SDL.LogCategory.GPU, $"Failed to load shader from disk! {fullPath}");
        return IntPtr.Zero;
    }

    var code = File.ReadAllBytes(fullPath);

    unsafe
    {
        fixed (byte* codePtr = code)
        {
            var entrypointPtr = Marshal.StringToHGlobalAnsi(entrypoint);
            var shaderInfo = new SDL.GPUShaderCreateInfo
            {
                CodeSize = (nuint)code.Length,
                Code = (IntPtr)codePtr,
                Entrypoint = entrypointPtr,
                Format = format,
                Stage = stage,
                NumSamplers = samplerCount,
                NumUniformBuffers = uniformBufferCount,
                NumStorageBuffers = storageBufferCount,
                NumStorageTextures = storageTextureCount
            };

            var shader = SDL.CreateGPUShader(device, shaderInfo);
            Marshal.FreeHGlobal(entrypointPtr);

            if (shader == IntPtr.Zero)
            {
                SDL.LogError(SDL.LogCategory.GPU, "Failed to create shader!");
                return IntPtr.Zero;
            }

            return shader;
        }
    }
}