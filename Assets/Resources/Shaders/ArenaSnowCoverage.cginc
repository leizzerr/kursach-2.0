#ifndef IRON_SERAPH_ARENA_SNOW_COVERAGE_INCLUDED
#define IRON_SERAPH_ARENA_SNOW_COVERAGE_INCLUDED

half RoadSnowHash(float2 tile)
{
    float3 h = frac(tile.xyx * float3(.1031, .0973, .1099));
    h += dot(h, h.yzx + 33.33);
    return frac((h.x + h.y) * h.z);
}

half RoadSnowNoise(float2 p)
{
    float2 tile = floor(p);
    half2 fraction = frac(p);
    fraction = fraction * fraction * (3.0h - 2.0h * fraction);
    half row1 = lerp(RoadSnowHash(tile), RoadSnowHash(tile + float2(1, 0)), fraction.x);
    half row2 = lerp(RoadSnowHash(tile + float2(0, 1)), RoadSnowHash(tile + float2(1, 1)), fraction.x);
    return lerp(row1, row2, fraction.y);
}

half3 ApplyArenaRoadSnow(half3 asphalt, float3 world, half upward, half outsideSnow)
{
    // Raised walls and fixtures use the same material in some imported meshes.
    if (world.y < -.14 || world.y > .20 || upward < .72h) return asphalt;

    float2 p = world.xz;
    float plazaEdge = max(abs(p.x), abs(p.y));
    bool plaza = plazaEdge > 19.0 && plazaEdge < 30.65;
    bool alley = abs(p.x) < 2.94 && p.y < -28.15 && p.y >= -47.35;
    bool sideStreet = abs(p.y + 10) < 2.02 && abs(p.x) > 51.45 && abs(p.x) < 77.55;
    bool district = plazaEdge > 30.5 && outsideSnow > .01h;
    if (!plaza && !alley && !sideStreet && !district) return asphalt;

    half largePatch = RoadSnowNoise(p * float2(.56, .34));
    half grain = RoadSnowNoise(p * 4.4 + 19.2);
    half snowTexture = .77h * largePatch + .23h * grain;
    half coverage = 0.0h;
    half tirePressure = 0.0h;

    if (district)
    {
        half nearEdge = smoothstep(30.5, 33.6, plazaEdge);
        coverage = outsideSnow * nearEdge * lerp(.23h, .96h, smoothstep(.19h, .73h, snowTexture));
    }

    if (plaza)
    {
        half verge = smoothstep(19.0, 30.3, plazaEdge);
        // Long, broken tongues of windblown snow taper toward the arena centre.
        coverage = verge * smoothstep(.20h, .66h, snowTexture + verge * .15h);
    }

    if (alley || sideStreet)
    {
        float across = alley ? p.x : p.y + 10.0;
        half curbSnow = smoothstep(1.07h, 2.28h, abs(across));
        // Tracks are staggered and fill in unevenly with snow as traffic wears them.
        half wandering = (largePatch - .5h) * .27h;
        half spacing = .77h + (grain - .5h) * .105h;
        half treadDistance = abs(abs(across - wandering) - spacing);
        half rut = 1.0h - smoothstep(.095h, .36h + .09h * largePatch, treadDistance);
        half opening = alley ? smoothstep(28.15, 31.7, -p.y) : 1.0h;
        half roadSnow = saturate(.87h + .25h * (snowTexture - .48h) + .21h * curbSnow - rut * (.70h + .20h * grain));
        coverage = lerp(coverage, roadSnow, opening);
        tirePressure = rut * opening * (1.0h - .76h * curbSnow);
    }

    half3 wet = asphalt * lerp(1.0h, .61h, tirePressure);
    half3 dirty = lerp(half3(.15h, .18h, .24h), half3(.36h, .40h, .48h), grain);
    half3 fresh = lerp(half3(.57h, .66h, .78h), half3(.76h, .83h, .90h), snowTexture);
    half3 snow = lerp(fresh, dirty, tirePressure * .87h);
    return lerp(wet, snow, coverage);
}

half3 ApplyArenaRoofSnow(half3 albedo, float3 world, half upward, half retention)
{
    if (retention < .01h || world.y < .38 || upward < .66h) return albedo;
    half shelteredGrain = RoadSnowNoise(world.xz * 1.15 + world.y * .37);
    half roofSlope = smoothstep(.66h, .95h, upward);
    half pack = smoothstep(.17h, .71h, shelteredGrain + roofSlope * .17h);
    half blend = retention * roofSlope * lerp(.42h, 1.0h, pack);
    half3 snow = lerp(half3(.60h, .68h, .78h), half3(.82h, .88h, .94h), shelteredGrain);
    return lerp(albedo, snow, blend);
}

#endif
