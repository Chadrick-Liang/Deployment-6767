// Material properties of the "Sprite Hue Shift" shaders. Include before CBUFFER_START(UnityPerMaterial) and put
// HUE_SHIFT_BAND_PROPERTIES inside every pass's CBUFFER so the SRP batcher sees one layout.
#ifndef HUE_SHIFT_BANDS_PROPERTIES_INCLUDED
#define HUE_SHIFT_BANDS_PROPERTIES_INCLUDED

#define HUE_SHIFT_BAND_PROPERTIES \
    float _Band1Hue; float _Band1Range; float _Band1Softness; float _Band1Shift; float _Band1Saturation; float _Band1Brightness; \
    float _Band2Hue; float _Band2Range; float _Band2Softness; float _Band2Shift; float _Band2Saturation; float _Band2Brightness; \
    float _MinSaturation; float _ShowBands;

#endif
