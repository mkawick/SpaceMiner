using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

// Where smoke or vapour leaves a building (a refinery's stacks), in the building's own space.
// RefinerySmoke draws it while the building is finished and powered.
[InternalBufferCapacity(6)]
public struct SmokeVent : IBufferElementData
{
    public float3 local;
}

// Cargo-hold indicator lights (the Bärare's storage cells), front to back. CargoLightSystem shows "on" for the
// first N lights and "off" for the rest, N rising with how full the hold is.
[InternalBufferCapacity(8)]
public struct CargoLight : IBufferElementData
{
    public Entity on, off;
}

public struct CargoLightsShown : IComponentData
{
    public int lit; // how many are on right now; -1 = not set up yet
}
