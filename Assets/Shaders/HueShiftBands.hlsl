// Shared hue-band recolouring for the "Sprite Hue Shift" shaders.
// Two hue bands (e.g. armor blue, visor/effect cyan). Pixels whose hue falls inside a band get their hue rotated
// (and optionally saturation / brightness scaled); everything else is untouched. Saturation and brightness of the
// original pixel are kept, so shading survives. Hue maths is done in sRGB so band hues match the colours in the art.
#ifndef HUE_SHIFT_BANDS_INCLUDED
#define HUE_SHIFT_BANDS_INCLUDED

// Include AFTER the pass's CBUFFER (which must contain HUE_SHIFT_BAND_PROPERTIES from HueShiftBandsProperties.hlsl).

half3 HSB_LinearToSRGB(half3 c)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    return c;
#else
    c = max(c, 0);
    half3 lo = c * 12.92;
    half3 hi = 1.055 * pow(c, 1.0 / 2.4) - 0.055;
    return lerp(lo, hi, step(0.0031308, c));
#endif
}

half3 HSB_SRGBToLinear(half3 c)
{
#if defined(UNITY_COLORSPACE_GAMMA)
    return c;
#else
    c = max(c, 0);
    half3 lo = c / 12.92;
    half3 hi = pow((c + 0.055) / 1.055, 2.4);
    return lerp(lo, hi, step(0.04045, c));
#endif
}

// x = hue (0..1), y = saturation, z = value
half3 HSB_RgbToHsv(half3 c)
{
    half4 K = half4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    half4 p = c.g < c.b ? half4(c.bg, K.wz) : half4(c.gb, K.xy);
    half4 q = c.r < p.x ? half4(p.xyw, c.r) : half4(c.r, p.yzx);
    half d = q.x - min(q.w, q.y);
    half e = 1.0e-4;
    return half3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
}

half3 HSB_HsvToRgb(half3 c)
{
    half3 p = abs(frac(c.xxx + half3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
    return c.z * lerp(1.0, saturate(p - 1.0), c.y);
}

// How much a hue (0..1) belongs to a band. centre / range / softness are in degrees.
half HSB_BandWeight(half hue, float centreDeg, float rangeDeg, float softDeg)
{
    half d = abs(frac(hue - centreDeg / 360.0 + 0.5) - 0.5) * 360.0; // circular distance in degrees, 0..180
    return 1.0 - smoothstep(rangeDeg, rangeDeg + max(softDeg, 0.001), d);
}

// rgb: linear (or gamma, matching the project) straight from the sprite texture.
half3 ApplyHueBands(half3 rgb)
{
    half3 srgb = HSB_LinearToSRGB(rgb);
    half3 hsv = HSB_RgbToHsv(srgb);

    // Greys / whites have no meaningful hue: fade the effect out below _MinSaturation.
    half satGate = smoothstep(_MinSaturation, _MinSaturation + 0.1, hsv.y);
    half w1 = HSB_BandWeight(hsv.x, _Band1Hue, _Band1Range, _Band1Softness) * satGate;
    half w2 = HSB_BandWeight(hsv.x, _Band2Hue, _Band2Range, _Band2Softness) * satGate;

    if (_ShowBands > 0.5)
    {
        // Debug: band 1 = red, band 2 = green, untouched = dimmed original.
        half3 dim = srgb * 0.25;
        return HSB_SRGBToLinear(saturate(dim + half3(w1, w2, 0)));
    }

    // If the bands overlap, split the pixel between them instead of applying both fully.
    half total = w1 + w2;
    if (total > 1.0) { w1 /= total; w2 /= total; }

    hsv.x = frac(hsv.x + (w1 * _Band1Shift + w2 * _Band2Shift) / 360.0);
    hsv.y = saturate(hsv.y * (1.0 + w1 * (_Band1Saturation - 1.0) + w2 * (_Band2Saturation - 1.0)));
    hsv.z = saturate(hsv.z * (1.0 + w1 * (_Band1Brightness - 1.0) + w2 * (_Band2Brightness - 1.0)));

    return HSB_SRGBToLinear(HSB_HsvToRgb(hsv));
}

#endif // HUE_SHIFT_BANDS_INCLUDED
