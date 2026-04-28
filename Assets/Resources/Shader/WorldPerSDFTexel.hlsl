#ifndef WORLD_PER_SDF_TEXEL_SG_INCLUDED
#define WORLD_PER_SDF_TEXEL_SG_INCLUDED

void WorldPerSdfTexel_float(float4 sdfTexelSize, out float worldPerTexel)
{
    float w = max(sdfTexelSize.z, 1.0);
    float h = max(sdfTexelSize.w, 1.0);

    float isOrtho = unity_OrthoParams.w;
    if (isOrtho < 0.5)
    {
        worldPerTexel = 1.0;
        return;
    }

    float orthoWidth  = unity_OrthoParams.x * 2.0;
    float orthoHeight = unity_OrthoParams.y * 2.0;

    float worldPerTexelX = orthoWidth / w;
    float worldPerTexelY = orthoHeight / h;

    worldPerTexel = 0.5 * (worldPerTexelX + worldPerTexelY);
}

#endif