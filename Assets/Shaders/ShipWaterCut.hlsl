// Ship water cut: a vertical prism in a ship's local space (convex outline in local XZ, local Y range) inside which
// water pixels are discarded, so the sea does not show inside the hull. Set every frame as global shader data by
// ShipWaterCut.cs on the ship, so it follows the ship when a Timeline moves or sinks it. No ShipWaterCut = no cut.
#ifndef COOPGAME_SHIP_WATER_CUT_INCLUDED
#define COOPGAME_SHIP_WATER_CUT_INCLUDED

#define SHIP_WATER_CUT_MAX_EDGES 64
float4x4 _ShipCutWorldToLocal;
float4 _ShipCutEdges[SHIP_WATER_CUT_MAX_EDGES];   // xy = outward edge normal in local XZ, z = plane distance
float4 _ShipCutRange;                             // x = edge count, y = local min Y, z = local max Y

void ShipWaterCutClip(float3 positionWS)
{
    int n = (int)_ShipCutRange.x;
    if (n < 3) return;
    float3 p = mul(_ShipCutWorldToLocal, float4(positionWS, 1)).xyz;
    if (p.y < _ShipCutRange.y || p.y > _ShipCutRange.z) return;
    [loop] for (int k = 0; k < n; k++)
    {
        float4 e = _ShipCutEdges[k];
        if (e.x * p.x + e.y * p.z > e.z) return;
    }
    clip(-1);
}
#endif
