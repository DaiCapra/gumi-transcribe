namespace GumiTranscribe.Presentation.Models;

/// <summary>Which models the hardware filter shows. Every model runs on the CPU, so only the GPU sets them apart.</summary>
public enum HardwareFilter
{
    All,

    /// <summary>Models that have loaded on the GPU here, which run on the CPU too.</summary>
    Gpu,

    /// <summary>Models that have not loaded on the GPU here.</summary>
    CpuOnly,
}
