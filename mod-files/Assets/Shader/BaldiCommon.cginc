// Shared pieces for the hand-written replacements of Baldi's Shader Graph shaders.
// The originals did not survive extraction (only their property lists did), so
// these are rebuilt for the built-in render pipeline from those properties and
// from how the game's code drives them.
#ifndef BALDI_COMMON_INCLUDED
#define BALDI_COMMON_INCLUDED

#include "UnityCG.cginc"

// The game's light map: one texel per 10-unit tile, at the tile's grid position
// (CoreGameManager.UpdateLighting writes SetPixel(tile.x, tile.z, colour)).
sampler2D _LightMap;
float4 _LightMap_TexelSize;
// High Graphics colour bounce (VR/BounceMap.cs): world x,z times _BaldiBounceST.xy.
sampler2D _BaldiBounce;
float4 _BaldiBounceST;
// Lighting Tuner (a tester, 11-26): High Graphics' numbers, set from the
// sliders in Resources/VR/LightingTune (VR/LightingTuner.cs). Until the
// tuner has sent them, the old numbers are used.
float _BaldiTuneOn;
float4 _BaldiTuneA;   // brightness, dark-room light, corner shadows, lamp pools
float4 _BaldiTuneB;   // floor shine, floor sheen, wall gloss, shine tightness
float4 _BaldiTuneC;   // colour glow, smoothness, room light, -
float4 _BaldiTint;    // colour of the light
#define BALDI_TA (_BaldiTuneOn > 0.5 ? _BaldiTuneA : float4(1.0, 0.12, 1.0, 0.3))
#define BALDI_TB (_BaldiTuneOn > 0.5 ? _BaldiTuneB : float4(0.9, 0.3, 1.0, 16.0))
#define BALDI_TC (_BaldiTuneOn > 0.5 ? _BaldiTuneC : float4(1.0, 1.0, 0.5, 0.0))
#define BALDI_TINT (_BaldiTuneOn > 0.5 ? _BaldiTint.rgb : float3(1.0, 1.0, 1.0))

fixed3 BaldiTile(float2 tile)
{
    return tex2Dlod(_LightMap, float4((tile + 0.5) * _LightMap_TexelSize.xy, 0, 0)).rgb;
}

// The light between tiles, blended by the graphics card in one read (12-26, lag).
// The game's light map is a filtered texture; whole numbers are a tile's own light.
fixed3 BaldiTileBlend(float2 tile)
{
    return tex2Dlod(_LightMap, float4((tile + 0.5) * _LightMap_TexelSize.xy, 0, 0)).rgb;
}

// 12-19 (a tester: "light pools only where there's an actual light"): which
// 10x10 squares have a real ceiling lamp (LightBeams.cs finds them). 1 = lamp.
sampler2D _BaldiLampMap;
float _BaldiLampMapOn;
float BaldiLampAt(float2 tile)
{
    if (_BaldiLampMapOn < 0.5) return 1.0;
    if (any(tile < 0.0) || any(tile > 127.0)) return 0.0;
    return tex2Dlod(_BaldiLampMap, float4((tile + 0.5) / 128.0, 0, 0)).r;
}

// The soft pools of the 3 by 3 lamps round a spot, added up (12-26, lag): each is
// exp(-(x*x + z*z) * k), so the nine together are (three across) x (three along).
float BaldiPools(float2 d, float k)
{
    float3 x = d.x + float3(1.0, 0.0, -1.0), z = d.y + float3(1.0, 0.0, -1.0);
    return dot(exp(-x * x * k), 1.0) * dot(exp(-z * z * k), 1.0);
}

// Light for a point in the world. Surfaces on a tile edge (walls) are nudged a
// little into the tile they face, so a wall takes its own tile's light. Floors,
// ceilings and the cutouts blend smoothly from tile to tile instead of in
// blocks, and every tile is brightest under its ceiling light, fading towards
// its edges, in a warm old-bulb colour (a tester: less cold, nicer lighting).
// Livelier (a tester again, same colours): brighter pools under the lamps,
// dark spots lifted a little so nothing goes muddy, walls a touch lighter or
// darker by which way they face so halls have depth, and the warm tint softer.
// The lighting setting (Options > Lighting, set by VR/LightingSetting.cs):
// 0 Normal - the game's own light, nothing added; 1 Dynamic - lamp pools,
// window-lit walls, depth; 2 Filmmaker - a moodier, cinematic grade on top.
// 3 to 16 are the extra looks (a tester): Snow day, Halloween, Christmas,
// Space, Alarm, Candle, Hospital, Sunrise, Infrared, Comic, Ghost, Lava,
// Arcade CRT and Eclipse, each the Dynamic light turned into its own look;
// 17 is Plus style, the clean, bright look of Baldi's Basics Plus.
// 18 is the Ray traced look (in the style of the "Baldi Ray-Tracing" mod).
float _BaldiLightMode;
float _BaldiLite;   // 12-19: 1 in VR (Quest or PC VR) = no reflections, shine, smoothing (too laggy)

float BaldiHash(float2 at)
{
    return frac(sin(dot(at, float2(12.9898, 78.233))) * 43758.5453);
}

fixed BaldiLuma(fixed3 c)
{
    return dot(c, fixed3(0.299, 0.587, 0.114));
}

// High Graphics (mode 19) only: textures smoothed instead of blocky. Four
// texels are blended by hand, each read exactly (no blur between mip
// levels), and wrapped inside their own square of the sheet (cellMax: the
// rooms' sheets hold floor, wall and ceiling side by side in 256 squares),
// so nothing from the next picture bleeds in and no lines show at seams.
float4 BaldiCellTexel(sampler2D t, float2 px, float2 lo, float2 cs, float4 texel)
{
    // Clamped to its own square (11-28): wrapping blended each tile's edge
    // with its opposite edge, a thin line on every tile = "poorly stitched".
    float2 q = clamp(floor(px), lo, lo + cs - 1.0);
    return tex2Dlod(t, float4((q + 0.5) * texel.xy, 0, 0));
}

fixed4 BaldiSmooth(sampler2D t, float2 uv, float4 texel, fixed4 c, float cellMax)
{
    if (_BaldiLightMode < 0.5) return c;   // smoothing stays on in VR (12-19: without it the lines came back)   // 12-19: Normal = plain old Baldi, no effects
    float2 size = texel.zw;
    float2 cs = min(size, cellMax);
    float2 at = frac(uv) * size;
    float2 lo = floor(at / cs) * cs;
    // How many texels one screen pixel covers.
    float2 dx = ddx(uv * size), dy = ddy(uv * size);
    float m = max(length(dx), length(dy));
    // A huge jump only happens where one tile's picture meets the next (the
    // seam); treating that as "far away" drew a thin line on every tile
    // edge (12-18), so a seam is smoothed like close up instead.
    if (m > 0.7 && m < 6.0)
    {
        // Far away: several texels per pixel, so average a spread of them
        // across the pixel (no sparkle or crawling in the distance).
        // Eight texels spread a little wider than the pixel, for no grain.
        float2 a = (dx + dy) * 0.35, b = (dx - dy) * 0.35, ax = dx * 0.7, ay = dy * 0.7;
        return (BaldiCellTexel(t, at + a, lo, cs, texel) + BaldiCellTexel(t, at - a, lo, cs, texel)
              + BaldiCellTexel(t, at + b, lo, cs, texel) + BaldiCellTexel(t, at - b, lo, cs, texel)
              + BaldiCellTexel(t, at + ax, lo, cs, texel) + BaldiCellTexel(t, at - ax, lo, cs, texel)
              + BaldiCellTexel(t, at + ay, lo, cs, texel) + BaldiCellTexel(t, at - ay, lo, cs, texel)) * 0.125 * BALDI_TC.y + c * (1.0 - BALDI_TC.y);
    }
    // Close up: blend the four nearest texels smoothly.
    float2 px = at - 0.5;
    float2 base = floor(px);
    // 12-18 ("why is everything so blurry"): sharp, not blurred - each
    // texel stays crisp and only its very edge (one screen pixel wide) is
    // smoothed, so no jaggies and no blur.
    float2 f = saturate((px - base - 0.5) / max(m, 0.001) + 0.5);
    // 12-19 (a tester: "smooth it", like his RTX video): the texels melt into each
    // other softly instead of little squares - but S-curved, so not blurry.
    float2 tt = px - base;
    f = lerp(f, tt * tt * (3.0 - 2.0 * tt), 0.8);
    fixed4 s00 = BaldiCellTexel(t, base, lo, cs, texel);
    fixed4 s10 = BaldiCellTexel(t, base + float2(1, 0), lo, cs, texel);
    fixed4 s01 = BaldiCellTexel(t, base + float2(0, 1), lo, cs, texel);
    fixed4 s11 = BaldiCellTexel(t, base + float2(1, 1), lo, cs, texel);
    return lerp(c, lerp(lerp(s00, s10, f.x), lerp(s01, s11, f.x), f.y), BALDI_TC.y);
}

// The room atlas (RoomController): floor at (0,0), ceiling (0,1), walls (1,1)
// and (1,0), 256 each. 12-18: the square is picked by which way the surface
// faces, never from the uv - at a tile's very edge the uv lands a hair inside
// the NEXT square, which drew a thin line of wall/ceiling colour on every tile
// border ("the lines everywhere").
// 12-26 (a tester: "it's really laggy"): the same picture with fewer reads. The
// plain picture is read only when it is used, and close up the four nearest
// texels are blended by the graphics card in one read (the rooms' sheets are
// filtered textures, see RoomController), kept inside their own square.
fixed4 BaldiSmoothCell(sampler2D t, float2 uv, float4 texel, float cellMax, float2 cell)
{
    float2 uvx = ddx(uv), uvy = ddy(uv);
    if (_BaldiLightMode < 0.5) return tex2Dgrad(t, uv, uvx, uvy);   // smoothing stays on in VR (12-19: without it the lines came back)   // 12-19: Normal = plain old Baldi, no effects
    float soft = BALDI_TC.y;
    fixed4 c = 0;
    if (soft < 0.999) c = tex2Dgrad(t, uv, uvx, uvy);
    float2 size = texel.zw;
    float2 cs = min(size, cellMax);
    float2 at = frac(uv) * size;
    float2 lo = cell * cs;
    // How many texels one screen pixel covers.
    float2 dx = uvx * size, dy = uvy * size;
    float m = max(length(dx), length(dy));
    // A huge jump only happens where one tile's picture meets the next (the
    // seam); treating that as "far away" drew a thin line on every tile
    // edge (12-18), so a seam is smoothed like close up instead.
    if (m > 0.7 && m < 6.0)
    {
        // Far away: several texels per pixel, so average a spread of them
        // across the pixel (no sparkle or crawling in the distance).
        // Eight texels spread a little wider than the pixel, for no grain.
        float2 a = (dx + dy) * 0.35, b = (dx - dy) * 0.35, ax = dx * 0.7, ay = dy * 0.7;
        return (BaldiCellTexel(t, at + a, lo, cs, texel) + BaldiCellTexel(t, at - a, lo, cs, texel)
              + BaldiCellTexel(t, at + b, lo, cs, texel) + BaldiCellTexel(t, at - b, lo, cs, texel)
              + BaldiCellTexel(t, at + ax, lo, cs, texel) + BaldiCellTexel(t, at - ax, lo, cs, texel)
              + BaldiCellTexel(t, at + ay, lo, cs, texel) + BaldiCellTexel(t, at - ay, lo, cs, texel)) * 0.125 * soft + c * (1.0 - soft);
    }
    // Close up: blend the four nearest texels smoothly.
    float2 px = at - 0.5;
    float2 base = floor(px);
    // 12-18 ("why is everything so blurry"): sharp, not blurred - each
    // texel stays crisp and only its very edge (one screen pixel wide) is
    // smoothed, so no jaggies and no blur.
    float2 f = saturate((px - base - 0.5) / max(m, 0.001) + 0.5);
    // 12-19 (a tester: "smooth it", like his RTX video): the texels melt into each
    // other softly instead of little squares - but S-curved, so not blurry.
    float2 tt = px - base;
    f = lerp(f, tt * tt * (3.0 - 2.0 * tt), 0.8);
    float2 spot = clamp(base + 0.5 + f, lo + 0.5, lo + cs - 0.5);
    return lerp(c, tex2Dlod(t, float4(spot * texel.xy, 0, 0)), soft);
}

// High Graphics colour bounce added on top (mode 19 only): the coloured
// glow off nearby things (BounceMap), strongest on the floor in front of
// them and low on the walls, as light of that colour.
fixed3 BaldiGlow(float3 worldPos, float3 worldNormal)
{
    if (_BaldiLightMode < 0.5) return 0;   // 12-19: Normal = plain old Baldi, no effects
    // Every lighting but Normal (off) (11-29: the red lockers' glow).
    float hasSurface = step(0.5, length(worldNormal));
    float3 n = worldNormal / max(length(worldNormal), 0.001);
    float k = saturate(n.y) * 0.5 + (1.0 - abs(n.y)) * 0.3 * (1.0 - smoothstep(0.0, 6.0, worldPos.y));
    fixed3 bounce = tex2Dlod(_BaldiBounce, float4(worldPos.xz * _BaldiBounceST.xy, 0, 0)).rgb;
    // 12-26 (a tester: "so much weird shine under the locker"): the tuner's
    // colour glow (5) is High Graphics' own number, and made this five times too
    // strong - the floor by the lockers was solid red. Never more than 1 here.
    return max(bounce, 0) * k * hasSurface * min(BALDI_TC.x, 1.0) * BALDI_TINT;
}

// Objects (desks, chairs, lockers, doors, machines) - a tester, 11-29:
// "more realistic and smoother". Rooms' walls and floors keep BaldiLight
// alone; things standing in the room are also shaded by where the room's
// ceiling lamp is: faces turned to it a little brighter, sides fading off
// smoothly (wrapped light, never black), undersides and the parts down by the
// floor in soft shadow. About as bright overall. Not in Normal (off), and
// flat pictures (no normal) are left alone.
fixed BaldiObjectShade(float3 worldPos, float3 worldNormal)
{
    if (_BaldiLightMode < 0.5) return 1.0;   // 12-19: Normal = plain old Baldi, no effects
    if (length(worldNormal) < 0.5) return 1.0;
    // The face's real direction, from its shape on screen: some models'
    // own normals point the wrong way (the desks' sides came out as bright
    // as their tops). Turned to face the viewer.
    float3 n = normalize(cross(ddy(worldPos), ddx(worldPos)));
    if (dot(n, _WorldSpaceCameraPos - worldPos) < 0.0) n = -n;
    // Toward the lamps round here, blended smoothly (12-18: one lamp per tile
    // made desks' shading jump at tile edges).
    float2 here = floor(worldPos.xz / 10.0);
    float3 toLamp = float3(0, 0.001, 0);
    for (int lx = -1; lx <= 1; lx++)
        for (int lz = -1; lz <= 1; lz++)
        {
            float2 lampAt = (here + float2(lx, lz) + 0.5) * 10.0;
            float2 d = abs(lampAt - worldPos.xz);
            float w = (1.0 - smoothstep(5.0, 15.0, d.x)) * (1.0 - smoothstep(5.0, 15.0, d.y));
            toLamp += normalize(float3(lampAt.x, 9.5, lampAt.y) - worldPos) * w;
        }
    toLamp = normalize(toLamp);
    // Tops full; upright sides fade softly with how much they face the lamp
    // (never so dark that doors look black - 11-29 "too dark by the doors");
    // undersides clearly dark; a soft shadow low down near the floor.
    float wrap = saturate((dot(n, toLamp) + 0.6) / 1.6);
    wrap = wrap * wrap * (3.0 - 2.0 * wrap);
    float diffuse = lerp(0.62, 1.1, wrap);
    float ground = lerp(0.78, 1.0, smoothstep(0.0, 2.5, worldPos.y));
    float under = lerp(1.0, 0.5, saturate(-n.y));
    return diffuse * ground * under;
}

// Real floor reflections (12-18, VR/FloorReflection.cs; High Graphics only):
// the school as seen from under the floor, looked up at this spot, added on
// floors, stronger when looking along the floor, softer straight down.
float _BaldiMetal;
sampler2D _BaldiReflect;
float4x4 _BaldiReflectVP;
float _BaldiReflectOn;
float BaldiPuddleHash(float2 c) { return frac(sin(dot(c, float2(127.1, 311.7))) * 43758.5453); }
float BaldiPuddleNoise(float2 p)
{
    float2 c = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(BaldiPuddleHash(c), BaldiPuddleHash(c + float2(1, 0)), f.x), lerp(BaldiPuddleHash(c + float2(0, 1)), BaldiPuddleHash(c + float2(1, 1)), f.x), f.y);
}
float BaldiPuddle(float2 xz)
{
    float n = BaldiPuddleNoise(xz * 0.11) * 0.7 + BaldiPuddleNoise(xz * 0.37 + 17.0) * 0.3;
    return smoothstep(0.70, 0.74, n);
}
fixed3 BaldiReflect(float3 worldPos, float3 worldNormal)
{
    if (_BaldiLightMode < 0.5 || _BaldiLite > 0.5) return 0;   // 12-19: Normal = plain old Baldi, no effects
    if (_BaldiReflectOn < 0.5) return 0;
    float up = saturate(worldNormal.y);
    if (up < 0.5) return 0;
    float4 clip = mul(_BaldiReflectVP, float4(worldPos, 1));
    if (clip.w <= 0.0) return 0;
    float2 uv = clip.xy / clip.w * 0.5 + 0.5;
    if (any(uv < 0.0) || any(uv > 1.0)) return 0;
    float3 toEye = normalize(_WorldSpaceCameraPos - worldPos);
    // 12-19 (a tester: "looks like glass, make it a real floor", his RTX
    // video): a real floor - blurry, faint, uneven, mostly the bright things.
    // Blurry: 9 spots round this one, wider further away.
    float dist = length(_WorldSpaceCameraPos - worldPos);
    float2 spread = float2(0.010, 0.016) * (0.7 + 0.08 * min(dist, 12.0));
    float3 col = tex2D(_BaldiReflect, uv).rgb * 0.2;
    col += tex2D(_BaldiReflect, uv + spread * float2( 1.0,  0.0)).rgb * 0.1;
    col += tex2D(_BaldiReflect, uv + spread * float2(-1.0,  0.0)).rgb * 0.1;
    col += tex2D(_BaldiReflect, uv + spread * float2( 0.0,  1.0)).rgb * 0.1;
    col += tex2D(_BaldiReflect, uv + spread * float2( 0.0, -1.0)).rgb * 0.1;
    col += tex2D(_BaldiReflect, uv + spread * float2( 0.7,  0.7) * 2.0).rgb * 0.1;
    col += tex2D(_BaldiReflect, uv + spread * float2(-0.7,  0.7) * 2.0).rgb * 0.1;
    col += tex2D(_BaldiReflect, uv + spread * float2( 0.7, -0.7) * 2.0).rgb * 0.1;
    col += tex2D(_BaldiReflect, uv + spread * float2(-0.7, -0.7) * 2.0).rgb * 0.1;
    // Mostly the bright things (lights, windows), walls only a little.
    float bright = dot(col, float3(0.3, 0.59, 0.11));
    col *= 0.35 + 0.65 * smoothstep(0.25, 0.9, bright);
    // Uneven: scuffed, duller spots and shinier spots across the floor.
    float wear = 0.55 + 0.45 * BaldiPuddleNoise(worldPos.xz * 0.45) * (0.6 + 0.4 * BaldiPuddleNoise(worldPos.xz * 1.7 + 5.0));
    // Faint looking down, more only when looking far along the floor.
    float fres = 0.05 + 0.25 * pow(1.0 - saturate(toEye.y), 4.0);
    return col * fres * wear * up * 1.2;   // 12-19: "like 1% stronger" - a tiny bit more (1.1); 12-26: "1% stronger" again (1.2)
}

// Reflections on everything else (12-18): the 360 picture of the room round
// the player (FloorReflection.cs), seen in the surface the way a gloss would:
// faint head-on, stronger at a glancing angle. "amount" is how shiny it is.
samplerCUBE _BaldiRoomCube;
fixed3 BaldiRoomReflect(float3 worldPos, float3 worldNormal, float amount)
{
    if (_BaldiLightMode < 0.5 || _BaldiLite > 0.5) return 0;   // 12-19: Normal = plain old Baldi, no effects
    if (_BaldiReflectOn < 0.5) return 0;
    float len = length(worldNormal);
    if (len < 0.5) return 0;
    float3 n = worldNormal / len;
    float3 toEye = normalize(_WorldSpaceCameraPos - worldPos);
    float3 r = reflect(-toEye, n);
    float fres = 0.35 + 0.65 * pow(1.0 - saturate(dot(n, toEye)), 3.0);
    // The metal look (Lighting Tuner "Metal", 12-18): everything shinier.
    // (12-18: the metal boost on these made the room swim; metal is for
    // floors only now)
    return texCUBE(_BaldiRoomCube, r).rgb * fres * amount;
}

// 12-18 (the lines on every tile edge): the 3 by 3 lamps round a spot, each
// faded out smoothly before it leaves the 3 by 3, so the shine never jumps
// where one tile meets the next.
float BaldiLampWeight(float2 lampAt, float2 at)
{
    float2 d = abs(lampAt - at);
    return (1.0 - smoothstep(8.0, 15.0, d.x)) * (1.0 - smoothstep(8.0, 15.0, d.y));
}

float BaldiLampSpec(float3 worldPos, float3 n, float3 toEye, float power)
{
    if (_BaldiLite > 0.5) return 0;   // 12-19: no shine in VR
    float2 here = floor(worldPos.xz / 10.0);
    float spec = 0.0;
    for (int lx = -1; lx <= 1; lx++)
        for (int lz = -1; lz <= 1; lz++)
        {
            float2 lampAt = (here + float2(lx, lz) + 0.5) * 10.0;
            float3 toLamp = normalize(float3(lampAt.x, 9.5, lampAt.y) - worldPos);
            spec += pow(saturate(dot(n, normalize(toLamp + toEye))), power) * BaldiLampWeight(lampAt, worldPos.xz) * BaldiLampAt(here + float2(lx, lz));   // real lamps only (12-19)
        }
    return spec;
}

// A bright, steady shine of the ceiling lights on shiny metal (the lockers,
// 12-18): from the 3 by 3 lamps round here, so it never jumps or swims.
fixed3 BaldiGlint(float3 worldPos, float3 worldNormal)
{
    if (_BaldiLightMode < 0.5 || _BaldiLite > 0.5) return 0;   // 12-19: Normal = plain old Baldi, no effects
    float len = length(worldNormal);
    if (len < 0.5) return 0;
    float3 n = worldNormal / len;
    float3 toEye = normalize(_WorldSpaceCameraPos - worldPos);
    float2 here = floor(worldPos.xz / 10.0);
    float spec = 0.0;
    for (int lx = -1; lx <= 1; lx++)
        for (int lz = -1; lz <= 1; lz++)
        {
            float2 lampAt = (here + float2(lx, lz) + 0.5) * 10.0;
            float3 toLamp = normalize(float3(lampAt.x, 9.5, lampAt.y) - worldPos);
            spec += pow(saturate(dot(n, normalize(toLamp + toEye))), 40.0) * BaldiLampWeight(lampAt, worldPos.xz);
        }
    float sheen = pow(1.0 - saturate(dot(n, toEye)), 4.0);
    return (0.6 * (1.0 - exp(-spec)) + 0.15 * sheen) * fixed3(1.0, 0.97, 0.92);
}

// Ambient occlusion and reflections (a tester), on in the normal looks:
// walls darker down where they meet the floor and up under the ceiling,
// and floors with a soft mirror of the lamp overhead and a sheen at low
// angles. Smooth per pixel; it never changes how textures are read.
// Ambient occlusion (12-18): soft dark along the bottom of walls and on
// the floor beside them, darkest in corners, from the solid map BounceMap
// keeps in _BaldiBounce's alpha. Returns how much light gets in (0..1).
// Sunny rooms and dim halls (12-19, a tester): rooms with outside windows
// brighter and a little warm near the windows, hallways without any a bit
// dimmer. _BaldiSun (LightBeams.cs, Mac): one pixel a tile, how sunny.
sampler2D _BaldiSun;
float4 _BaldiSunST;
float _BaldiSunOn;
fixed3 BaldiSun(float3 worldPos)
{
    if (_BaldiLightMode < 0.5) return 1;   // 12-19: Normal = plain old Baldi, no effects
    if (_BaldiSunOn < 0.5) return 1;
    float sun = tex2Dlod(_BaldiSun, float4(worldPos.xz * _BaldiSunST.xy, 0, 0)).r;
    return lerp(fixed3(0.86, 0.87, 0.9), fixed3(1.22, 1.13, 0.98), sun);
}

float BaldiOcclusion(float3 worldPos, float3 n, float hasSurface)
{
    float occ = tex2Dlod(_BaldiBounce, float4((worldPos.xz + n.xz * 1.3) * _BaldiBounceST.xy, 0, 0)).a;
    float wallPart = (1.0 - abs(n.y)) * hasSurface;
    float floorPart = saturate(n.y) * hasSurface;
    float ceilPart = saturate(-n.y) * hasSurface;
    // a wall always has itself beside it: only what is MORE than that (a
    // corner, a locker next to it) darkens it, and most near the floor
    // (a straight wall fills ~0.2 of the blurred map beside it, a corner ~0.4)
    float wallOcc = saturate((occ - 0.2) * 3.5) * (1.0 - 0.55 * smoothstep(0.0, 6.0, worldPos.y));
    float amount = floorPart * saturate(occ * 2.6) * 0.55 + wallPart * wallOcc * 0.55 + ceilPart * saturate((occ - 0.2) * 3.0) * 0.3;
    return 1.0 - saturate(amount);
}

fixed3 BaldiAOReflect(fixed3 o, float3 worldPos, float3 worldNormal, float2 p)
{
    float hasSurface = step(0.5, length(worldNormal));
    float3 n = worldNormal / max(length(worldNormal), 0.001);
    float wallPart = (1.0 - abs(n.y)) * hasSurface;
    float floorPart = saturate(n.y) * hasSurface;
    float low = 0.74 + 0.26 * smoothstep(0.0, 2.0, worldPos.y);
    float high = 1.0 - 0.16 * smoothstep(7.5, 10.0, worldPos.y);
    o *= lerp(1.0, low * high, wallPart);
    o *= BaldiOcclusion(worldPos, n, hasSurface) * BaldiSun(worldPos);
    float3 toEye = normalize(_WorldSpaceCameraPos - worldPos);
    float spec = 1.0 - exp(-BaldiLampSpec(worldPos, n, toEye, 30.0));   // smooth across tile edges (12-18)
    float fres = pow(1.0 - saturate(dot(n, toEye)), 4.0);
    o += floorPart * (0.28 * spec + 0.12 * fres) * (0.5 + 0.5 * o);
    return o;
}

// The extra looks, made from the Dynamic light (lit), the game's own light
// for the room (light) and how near the room's lamp the point is (near).
fixed3 BaldiLook(fixed3 lit, fixed3 light, float near, float hasSurface, float3 worldPos, float3 worldNormal, float2 p, float2 fromLamp, float height, float shine)
{
    int mode = (int)round(_BaldiLightMode);
    float t = _Time.y;
    float2 tile = floor(p / 10.0);
    float sprite = 1.0 - hasSurface;
    fixed3 o = lit;
    if (mode == 3)
    {
        // Snow day: bright, cold white light, the halls a pale blue.
        o = lit * fixed3(0.93, 0.99, 1.13) * 1.15 + light * fixed3(0.05, 0.06, 0.08) * saturate(abs(worldNormal.x) + abs(worldNormal.z));
    }
    else if (mode == 4)
    {
        // Halloween: orange and purple, the lamps flickering like pumpkins.
        fixed3 orange = fixed3(1.3, 0.62, 0.18);
        fixed3 purple = fixed3(0.72, 0.42, 1.15);
        float mixAt = 0.5 + 0.5 * sin(worldPos.x * 0.07 + worldPos.z * 0.05);
        float flick = 0.8 + 0.2 * sin(t * 9.0 + BaldiHash(tile) * 40.0);
        o = lit * 0.62 * lerp(orange, purple, mixAt) + light * orange * near * near * 0.35 * flick;
    }
    else if (mode == 5)
    {
        // Christmas: warm light, with red and green twinkling up by the lamps.
        float h = BaldiHash(tile);
        fixed3 twinkle = frac(h * 7.0 + floor(t * 1.5 + h * 3.0) * 0.5) < 0.5 ? fixed3(1.0, 0.12, 0.1) : fixed3(0.12, 1.0, 0.25);
        float blink = 0.6 + 0.4 * sin(t * 3.0 + h * 20.0);
        o = lit * fixed3(1.08, 1.0, 0.86) + light * twinkle * (0.06 + 0.22 * height * height) * blink;
    }
    else if (mode == 6)
    {
        // Space: nearly dark and purple, with tiny twinkling stars on everything.
        float h = BaldiHash(floor(worldPos.xz * 1.6) + floor(worldPos.y * 1.6) * 17.0);
        float star = step(0.985, h) * (0.6 + 0.4 * sin(t * 3.0 + h * 60.0)) * hasSurface;
        o = lit * fixed3(0.32, 0.26, 0.5) + fixed3(0.9, 0.9, 1.0) * star * 2.0;
    }
    else if (mode == 7)
    {
        // Alarm: the normal light, with a red beam spinning round each lamp.
        float beam = pow(saturate(cos(atan2(fromLamp.y, fromLamp.x) - t * 4.0)), 8.0);
        o = lit * 0.8 + light * fixed3(1.0, 0.06, 0.03) * beam * 0.9;
    }
    else if (mode == 8)
    {
        // Candle: small, warm, wobbly pools of light, deep dark between.
        float h = BaldiHash(tile);
        float flick = 0.85 + 0.15 * sin(t * 11.0 + h * 30.0) * sin(t * 7.3 + h * 11.0);
        o = light * fixed3(1.25, 0.75, 0.35) * (0.06 + 1.15 * pow(near, 2.5) * flick) * (1.0 + shine);
    }
    else if (mode == 9)
    {
        // Hospital: harsh, cold, greenish strip lights that now and then flicker.
        float flick = 0.97 + 0.06 * step(0.96, BaldiHash(float2(floor(t * 12.0), 1.0)));
        o = lerp(BaldiLuma(lit).xxx, lit, 0.4) * fixed3(0.88, 1.06, 0.95) * 1.14 * flick;
    }
    else if (mode == 10)
    {
        // Sunrise: soft pink and peach, glowing in from the windows.
        o = lit * lerp(fixed3(1.12, 0.93, 0.84), fixed3(1.08, 0.85, 1.0), height) * 1.04 + light * fixed3(0.22, 0.11, 0.09) * saturate(worldNormal.x);
    }
    else if (mode == 11)
    {
        // Infrared: characters and things hot, the school cold (the heat
        // colours are put on in BaldiSaturate).
        o = sprite > 0.5 ? lit * 2.2 : lit * (0.35 + 0.4 * near);
    }
    else if (mode == 12)
    {
        // Comic: light in three flat steps, with hard dark shadows.
        fixed l = BaldiLuma(lit);
        fixed q = max(floor(l * 3.0 + 0.5) / 3.0, 0.12);
        o = lit / max(l, 0.01) * q;
    }
    else if (mode == 13)
    {
        // Ghost: pale, washed-out light, and the characters glowing.
        o = lerp(BaldiLuma(lit).xxx, lit, 0.35) * fixed3(0.85, 1.0, 1.1) * 0.85 + sprite * fixed3(0.25, 0.36, 0.4) * (0.8 + 0.2 * sin(t * 2.0));
    }
    else if (mode == 14)
    {
        // Lava: the light comes up orange from the floor, not down from the ceiling.
        float up = 1.0 - height;
        float pulse = 0.9 + 0.1 * sin(t * 2.0 + worldPos.x * 0.3 + worldPos.z * 0.2);
        o = light * fixed3(1.5, 0.55, 0.15) * (0.18 + 1.1 * up * up) * pulse;
        o += fixed3(0.5, 0.15, 0.02) * step(0.5, worldNormal.y) * pulse;
    }
    else if (mode == 15)
    {
        // Arcade CRT: lines across the picture and darker, rounded edges, like an old TV.
        float4 clip = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
        float2 sp = clip.xy / clip.w;
        float row = (sp.y * 0.5 + 0.5) * _ScreenParams.y;
        o = lit * 1.08 * (0.8 + 0.2 * sin(row * 1.5708)) * (1.0 - 0.3 * dot(sp, sp));
    }
    else if (mode == 16)
    {
        // Eclipse: almost dark, with a thin ring of light round the edge of what you see.
        float4 clip = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
        float2 sp = clip.xy / clip.w;
        float r = length(sp);
        o = lit * 0.12 + light * fixed3(1.2, 0.9, 0.6) * exp(-pow((r - 0.85) * 7.0, 2.0)) * 0.8;
    }
    else if (mode == 17)
    {
        // Plus style: Baldi's Basics Plus - clean, bright and even, no lamp
        // pools or moody darks, a slightly cool white, and walls only a touch
        // lighter or darker by which way they face so corners still read.
        // 12-19 ("Plus style is way too bright"): lower, since every lighting got
        // brighter on top of this (x1.2 + the screen's colour boost) and walls went pure white.
        o = (light * 0.35 + 0.37) * fixed3(0.99, 1.0, 1.03) * (1.0 + 0.04 * worldNormal.x - 0.03 * worldNormal.z);
        return o;
    }
    else if (mode == 18)
    {
        // Ray traced look (a tester): in the style of the "Baldi Ray-Tracing" mod's
        // light - one warm sun (1, 0.96, 0.84) through the windows over a
        // neutral sky ambient (0.21, 0.23, 0.26), darker corners where walls
        // meet the floor, and glossy floors and walls.
        float3 n = worldNormal / max(length(worldNormal), 0.001);
        float3 sunDir = normalize(float3(0.45, 0.8, 0.35));
        float ndl = lerp(0.6, saturate(dot(n, sunDir)), hasSurface);
        fixed3 amb = fixed3(0.21, 0.227, 0.259) * 2.3;
        fixed3 sun = fixed3(1.0, 0.96, 0.84) * (0.25 + 0.6 * ndl);
        float wallPart = 1.0 - abs(n.y);
        float corner = lerp(1.0, 0.7 + 0.3 * saturate(worldPos.y / 2.5), wallPart * hasSurface);
        o = (light * 0.7 + 0.15) * (amb + sun) * corner * (1.0 + 0.12 * near);
        o *= 1.0 + 1.7 * shine;
        return o * (1.0 + 0.15 * (1.0 - o)) / (1.0 + 0.08 * o);
    }
    else if (mode == 19)
    {
        // High Graphics (a tester): the light of "Baldi's Basics but With
        // High Graphics Remastered" - no lamps at all, one flat white
        // ambient light (1, 1, 1) so every room is evenly, fully lit, plus
        // its ambient occlusion: soft shadow low on the walls where they meet
        // the floor and just under the ceiling. Characters and items (no
        // surface) stay fully lit.
        float3 n = worldNormal / max(length(worldNormal), 0.001);
        float wallPart = (1.0 - abs(n.y)) * hasSurface;
        float floorPart = saturate(n.y) * hasSurface;
        float low = 0.58 + 0.42 * smoothstep(0.0, 2.6, worldPos.y);
        float high = 1.0 - 0.25 * smoothstep(7.0, 10.0, worldPos.y);
        // Ceilings: soft shadow toward the room's edges, bright under the lamp.
        float ceilPart = saturate(-n.y) * hasSurface;
        float2 inTile = abs(frac(p / 10.0) - 0.5) * 2.0;
        float ceilShade = 1.0 - 0.18 * smoothstep(0.4, 1.0, max(inTile.x, inTile.y));
        float4 tA = BALDI_TA, tB = BALDI_TB, tC = BALDI_TC;
        low = lerp(1.0, low, tA.z);
        high = lerp(1.0, high, tA.z);
        ceilShade = lerp(1.0, ceilShade, tA.z);
        // The room's own light, blended smoothly everywhere: along a wall
        // (never through it) as well as across floors and ceilings, so it
        // never steps from tile to tile.
        fixed3 room = light;
        if (wallPart > 0.5)
        {
            float2 along = abs(n.x) > abs(n.z) ? float2(0, 1) : float2(1, 0);
            float g = dot(p / 10.0 - 0.5, along);
            float2 base = floor(p / 10.0) * (1.0 - along) + floor(g) * along;
            room = BaldiTileBlend(base + along * smoothstep(0.0, 1.0, frac(g)));
        }
        // Darker and moodier overall (a tester: "still so bright"), rooms
        // following their own light smoothly, a soft pool under each lamp.
        // Smooth lamp light (11-29, a tester: wall lighting looked sharp):
        // each of the 3 by 3 lamps round here adds a soft round glow, so the
        // light rises and falls evenly along walls and floors with no hard
        // edge where one tile's pool used to cut off.
        float2 tp = p / 10.0;
        float2 tileHere = floor(tp);
        float glow = BaldiPools(tp - tileHere - 0.5, 5.0);
        float softNear = saturate((glow - 0.5) / 0.53);
        float pool19 = 1.0 - 0.5 * tA.w + tA.w * softNear;
        fixed3 lit19 = (tA.y + tC.z * room) * pool19 * lerp(1.0, low * high, wallPart) * lerp(1.0, ceilShade, ceilPart);
        // Colour bounced off what is nearby (BounceMap): the red lockers glow
        // softly red on the floor in front of them and low on the walls.
        fixed3 bounce = tex2Dlod(_BaldiBounce, float4(worldPos.xz * _BaldiBounceST.xy, 0, 0)).rgb;
        float bounceHere = floorPart * 0.9 + wallPart * 0.5 * (1.0 - smoothstep(0.0, 7.0, worldPos.y));
        lit19 += lit19 * bounce * bounceHere * hasSurface * tC.x;
        // Shinier: floors catch a soft reflection of the lamp overhead and a
        // sheen at low angles; walls a faint gloss.
        float3 toEye = normalize(_WorldSpaceCameraPos - worldPos);
        // Every lamp nearby (the 3 by 3 round this spot) adds its own
        // reflection, so the shine flows smoothly across the floor instead of
        // jumping at each tile's edge.
        float2 here = floor(p / 10.0);
        float spec = 0.0;
        for (int lx = -1; lx <= 1; lx++)
        {
            for (int lz = -1; lz <= 1; lz++)
            {
                float2 lampAt = (here + float2(lx, lz) + 0.5) * 10.0;
                float3 toLamp = normalize(float3(lampAt.x, 9.5, lampAt.y) - worldPos);
                spec += pow(saturate(dot(n, normalize(toLamp + toEye))), tB.w) * BaldiLampWeight(lampAt, worldPos.xz);
            }
        }
        spec = 1.0 - exp(-spec);   // soft, never blown out where lamps overlap
        float fres = pow(1.0 - saturate(dot(n, toEye)), 3.0);
        // Glossy, polished floors: a big bright reflection of the lamps and a
        // strong sheen when looking along them; walls a soft gloss.
        lit19 += (floorPart * (tB.x * spec + tB.y * fres) + wallPart * tB.z * (0.18 * spec + 0.04 * fres)) * (0.4 + 0.6 * room);
        return lit19 * tA.x * BALDI_TINT * BaldiOcclusion(worldPos, n, hasSurface) * BaldiSun(worldPos);
    }
    return o * (1.0 + 0.08 * (1.0 - o)) / (1.0 + 0.05 * o);
}

fixed3 BaldiLightBase(float3 worldPos, float3 worldNormal)
{
    float2 p = worldPos.xz + worldNormal.xz * 1.0;
    fixed3 light;
    if (abs(worldNormal.x) + abs(worldNormal.z) > 0.5)
    {
        // A wall: its own room's light only, so none leaks through it,
        // blended smoothly ALONG the wall (12-18 "smooth everything": it
        // used to step from tile to tile).
        float2 along = abs(worldNormal.x) > abs(worldNormal.z) ? float2(0, 1) : float2(1, 0);
        float ga = dot(p / 10.0 - 0.5, along);
        float2 wb = floor(p / 10.0) * (1.0 - along) + floor(ga) * along;
        light = BaldiTileBlend(wb + along * smoothstep(0.0, 1.0, frac(ga)));
    }
    else
    {
        float2 g = p / 10.0 - 0.5;
        float2 corner = floor(g);
        float2 f = smoothstep(0.0, 1.0, frac(g));
        light = BaldiTileBlend(corner + f);
    }
    // 12-26 (lag): these two use nothing below but the room's own light.
    if (_BaldiLightMode < 0.5) return light;
    if (_BaldiLightMode > 16.5 && _BaldiLightMode < 17.5) return BaldiLook(light, light, 1.0, 1.0, worldPos, worldNormal, p, 0, 0, 0);
    float2 fromLamp = frac(p / 10.0) - 0.5;
    // Much brighter right under each lamp, with a soft glow round it.
    // 12-18 "smooth everything": every lamp of the 3 by 3 round here adds
    // a soft round glow, so the pools melt into each other instead of each
    // tile having its own pool with a crease where two meet.
    float2 tpN = p / 10.0;
    float2 tileN = floor(tpN);
    float glowN = 0.0;
    if (_BaldiLampMapOn < 0.5) glowN = BaldiPools(tpN - tileN - 0.5, 6.0);   // every tile has a lamp (the headset)
    else
    for (int nx = -1; nx <= 1; nx++)
        for (int nz = -1; nz <= 1; nz++)
        {
            float2 dN = tpN - (tileN + float2(nx, nz) + 0.5);
            glowN += exp(-dot(dN, dN) * 6.0) * BaldiLampAt(tileN + float2(nx, nz));   // only real lamps make a pool (12-19)
        }
    float near = saturate((glowN - 0.45) / 0.62);
    float pool = 0.84 + 0.30 * near + 0.18 * near * near;
    // Walls lit a little differently by which way they face, warmer one way
    // and cooler the other, like light coming in from windows.
    float facing = 1.0 + 0.09 * worldNormal.x - 0.06 * worldNormal.z;
    fixed3 tint = lerp(fixed3(0.98, 1.0, 1.04), fixed3(1.08, 1.0, 0.88), saturate(0.5 + 0.5 * worldNormal.x + 0.5 * abs(worldNormal.y)));
    // Walls brighter up near the lamps and a little darker down by the
    // floor, so rooms have depth.
    float wall = 1.0 - abs(worldNormal.y);
    float height = saturate(worldPos.y / 10.0);
    float upWall = lerp(1.0, 0.86 + 0.24 * height, wall);
    if (_BaldiLightMode < 0.5) return light;
    // A slightly shiny, metallic finish (a tester): a soft highlight from
    // the room's ceiling lamp and a sheen at glancing angles, in the
    // surface's own colour (it brightens, never changes the colour).
    // Flat pictures (characters, items) have no surface to shine.
    float hasSurface = step(0.5, length(worldNormal));
    float3 n = worldNormal / max(length(worldNormal), 0.001);
    float3 toEye = normalize(_WorldSpaceCameraPos - worldPos);
    float glint = (1.0 - exp(-BaldiLampSpec(worldPos, n, toEye, 20.0))) * (0.5 + 0.5 * near);   // smooth across tile edges (12-18)
    float sheen = pow(1.0 - saturate(dot(n, toEye)), 4.0);
    float shine = hasSurface * (0.32 * glint + 0.10 * sheen);
    if (_BaldiLightMode > 1.5 && _BaldiLightMode < 2.5)
    {
        // Filmmaker: deeper darks between the lamps and brighter pools right
        // under them, like a lit film set; darker overall, with warm,
        // yellowy lamps.
        float film = (0.70 + 0.42 * near + 0.34 * near * near) * 0.86;
        fixed3 set = (light * 0.88 + 0.03) * film * facing * tint * fixed3(1.14, 0.965, 0.66) * lerp(1.0, 0.8 + 0.36 * height, wall) * 1.08;
        // A warm orange glow round each lamp, as if the light hangs in the air.
        set += light * fixed3(0.16, 0.08, 0.02) * near * near;
        return BaldiAOReflect(set * (1.0 + 0.1 * (1.0 - set)) / (1.0 + 0.04 * set) * (1.0 + 0.9 * shine), worldPos, worldNormal, p);
    }
    fixed3 lit = (light * 0.9 + 0.08) * pool * facing * tint * upWall * 1.06;
    if (_BaldiLightMode > 2.5) return BaldiLook(lit, light, near, hasSurface, worldPos, worldNormal, p, fromLamp, height, shine);
    // A gentle film-like curve: richer darks and soft, unblown highlights.
    return BaldiAOReflect(lit * (1.0 + 0.12 * (1.0 - lit)) / (1.0 + 0.06 * lit) * (1.0 + shine), worldPos, worldNormal, p);
}

// 12-19 (a tester): a few ceiling lamps flicker (LightBeams.cs sets these):
// xyz = the lamp, w = how dark it is right now.
float4 _BaldiFlick0, _BaldiFlick1, _BaldiFlick2;
float BaldiFlickOne(float3 worldPos, float4 f)
{
    if (f.w <= 0.0) return 1.0;
    float d = distance(worldPos.xz, f.xz);
    return 1.0 - f.w * saturate(1.0 - d / 13.0);
}
float4 _BaldiOut0, _BaldiOut1, _BaldiOut2, _BaldiOut3;   // min x, min z, max x, max z
float BaldiOutOne(float2 p, float4 r)
{
    if (r.z <= r.x) return 0.0;
    float2 inX = smoothstep(r.xy - 0.5, r.xy + 1.0, p) * (1.0 - smoothstep(r.zw - 1.0, r.zw + 0.5, p));
    return inX.x * inX.y;
}
float BaldiOutside(float3 worldPos)
{
    float2 p = worldPos.xz;
    return saturate(BaldiOutOne(p, _BaldiOut0) + BaldiOutOne(p, _BaldiOut1) + BaldiOutOne(p, _BaldiOut2) + BaldiOutOne(p, _BaldiOut3));
}
fixed3 BaldiLight(float3 worldPos, float3 worldNormal)
{
    if (_BaldiLightMode < 0.5) return BaldiTile(floor((worldPos.xz + worldNormal.xz) / 10.0));   // 12-19: Normal = plain old Baldi, no effects
    // 12-19 (a tester picked "outside is too dark"): the outdoor areas
    // (LightBeams.cs sends their rectangles) get bright, warm daylight.
    // * 1.1: everything a bit brighter in every lighting (12-19, "everything's a bit darker now")
    return BaldiLightBase(worldPos, worldNormal) * 1.2 * lerp(1.0, float3(1.5, 1.42, 1.28), BaldiOutside(worldPos));
}

// Richer colour (a tester: a bit more saturated). The amount is global
// (_VRSaturation, set by VRRig); a material's _VRSat scales how much of it
// applies (0 for the desks and tables, which stay as they are).
float _VRSaturation;
// More contrast on everything, in every lighting (12-18).
fixed3 BaldiContrast(fixed3 c)
{
    if (_BaldiLightMode < 0.5) return c;   // 12-19: Normal = plain old Baldi, no effects
    c = saturate(c);
    return lerp(c, c * c * (3.0 - 2.0 * c), 0.22);
}

fixed3 BaldiSaturate(fixed3 c, float amount)
{
    if (_BaldiLightMode < 0.5) return c;   // 12-19: Normal = plain old Baldi, no effects
    float boost = lerp(1.0, max(_VRSaturation, 1.0), amount);
    fixed luma = dot(c, fixed3(0.299, 0.587, 0.114));
    c = saturate(lerp(luma.xxx, c, boost));
    int mode = (int)round(_BaldiLightMode);
    if (mode == 11)
    {
        // Infrared: brightness as heat, blue for cold up to yellow for hot.
        fixed h = saturate(dot(c, fixed3(0.299, 0.587, 0.114)) * 1.3);
        c = h < 0.33 ? lerp(fixed3(0.02, 0.02, 0.25), fixed3(0.45, 0.05, 0.6), h * 3.0)
          : h < 0.66 ? lerp(fixed3(0.45, 0.05, 0.6), fixed3(1.0, 0.2, 0.05), h * 3.0 - 1.0)
          : lerp(fixed3(1.0, 0.2, 0.05), fixed3(1.0, 0.95, 0.3), h * 3.0 - 2.0);
    }
    else if (mode == 17)
    {
        // Plus style: clean, slightly bolder colour.
        luma = dot(c, fixed3(0.299, 0.587, 0.114));
        c = lerp(luma.xxx, c, 1.12);
    }
    else if (mode == 12)
    {
        // Comic: bold colour.
        luma = dot(c, fixed3(0.299, 0.587, 0.114));
        c = lerp(luma.xxx, c, 1.5);
    }
    else if (mode == 9 || mode == 13)
    {
        // Hospital and Ghost: washed out.
        luma = dot(c, fixed3(0.299, 0.587, 0.114));
        c = lerp(luma.xxx, c, 0.55);
    }
    if (mode == 2)
    {
        // Filmmaker's grade: a little less colour, cool shadows, warm
        // highlights and a soft S-curve of contrast.
        luma = dot(c, fixed3(0.299, 0.587, 0.114));
        c = lerp(luma.xxx, c, 0.86);
        c *= lerp(fixed3(0.90, 0.97, 1.08), fixed3(1.07, 1.0, 0.88), saturate(luma * 1.4));
        c = lerp(c, c * c * (3.0 - 2.0 * c), 0.4);
    }
    return BaldiContrast(c);
}

#endif

// 12-18 (a tester): characters turn to face you in choppy steps. The game
// (Shadows.Turn) works out which way each one faces, in choppy steps, and
// hands it over as faceAngle; without that the sprite faces you smoothly.
float3 BaldiChoppyFace(float3 toEye, float choppy, float faceAngle)
{
    if (choppy > 0.5) return float3(cos(faceAngle), 0, sin(faceAngle));
    float2 d = normalize(toEye.xz + float2(0.00001, 0));
    return float3(d.x, 0, d.y);
}
