// CRT monitor look for the top-down camera (CrtEffect.cs). Built-in render pipeline image effect.
// Pass 0: the CRT composite. Pass 1: 9-tap blur used to build the phosphor glow (bloom) texture.
// Everything scales with _Strength (0 = untouched picture). Nothing flashes: the only time-based
// terms are a faint film-grain noise and a 0.6 % brightness drift at 0.7 Hz.
Shader "Hidden/NoisyRoom/CrtEffect"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Bloom ("Bloom", 2D) = "black" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _Bloom;
    float _Strength, _Distortion, _ForceGlitch;
    float2 _BlurDir;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    float hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

    float4 fragCrt(v2f i) : SV_Target
    {
        float s = _Strength;
        float2 c = i.uv * 2 - 1;
        // barrel curvature, slightly zoomed so the bezel only takes the very corners
        float2 cc = c * (1 + 0.055 * s * dot(c, c)) / (1 + 0.035 * s);
        float2 uv = cc * 0.5 + 0.5;

        // ---- classic analogue distortion (separate slider) ----
        float dist = _Distortion;
        float t = _Time.y;
        float lineY = floor(uv.y * _MainTex_TexelSize.w);
        // horizontal sync wobble: a small per-scanline sine offset that drifts slowly
        uv.x += (sin(lineY * 0.11 + t * 1.7) * 0.6 + sin(lineY * 0.021 - t * 0.6) * 0.4) * 0.0011 * dist;
        // interlace jitter: alternate lines nudged half a pixel, swapping each frame pair
        float parity = fmod(floor(t * 30.0), 2.0);
        uv.x += (fmod(lineY + parity, 2.0) - 0.5) * _MainTex_TexelSize.x * 0.8 * dist;
        // occasional tracking glitch: every ~29 s (varies) a thin band slides sideways for 0.2 s
        float cyc = floor(t / 29.0);
        float ph = t - cyc * 29.0 - hash(float2(cyc, 3.1)) * 9.0;
        float gl = max(step(0.0, ph) * step(ph, 0.2), _ForceGlitch);
        float gy = _ForceGlitch > 0.5 ? 0.42 : 0.15 + 0.7 * hash(float2(cyc, 7.7));
        float band = gl * (1 - smoothstep(0.008, 0.016, abs(uv.y - gy)));
        uv.x += band * 0.025 * (hash(float2(cyc, 1.3)) > 0.5 ? 1 : -1) * max(dist, 0.3 * _ForceGlitch);

        // rounded dark bezel corners
        float r = 0.09 * s + 1e-4;
        float2 q = abs(cc);
        float2 d = max(q - (1 - r), 0);
        float bez = 1 - smoothstep(r - 0.012, r, length(d));
        bez *= step(q.x, 1) * step(q.y, 1);

        // chromatic fringing toward the edges
        float2 off = cc * dot(cc, cc) * 0.0022 * s;
        float3 col;
        col.r = tex2D(_MainTex, uv + off).r;
        col.g = tex2D(_MainTex, uv).g;
        col.b = tex2D(_MainTex, uv - off).b;
        // chroma bleed: colour trails to the right (sample a little to the left and blend the chroma)
        float2 tx = float2(_MainTex_TexelSize.x, 0);
        float3 smear = (tex2D(_MainTex, uv - tx * 2).rgb + tex2D(_MainTex, uv - tx * 4).rgb + tex2D(_MainTex, uv - tx * 7).rgb) / 3;
        float yL = dot(col, float3(0.299, 0.587, 0.114)), yS = dot(smear, float3(0.299, 0.587, 0.114));
        col = lerp(col, yL + (smear - yS), 0.55 * dist);

        // phosphor glow from bright areas
        col += tex2D(_Bloom, uv).rgb * 0.45 * s;

        float2 px = uv * _MainTex_TexelSize.zw;
        // scanlines: one dark line every 3 pixels, brighter pixels bleed over them
        float lum = dot(col, float3(0.299, 0.587, 0.114));
        float scan = 0.5 + 0.5 * cos(px.y * 6.2831853 / 3.0);
        col *= 1 - 0.28 * s * scan * (1 - 0.5 * saturate(lum));
        // aperture grille (RGB stripes)
        float m = fmod(floor(px.x), 3.0);
        float3 mask = m < 1 ? float3(1, 0.86, 0.86) : (m < 2 ? float3(0.86, 1, 0.86) : float3(0.86, 0.86, 1));
        col *= lerp(1, mask, 0.55 * s);
        // gentle warm-highlight / teal-shadow cast
        float3 tint = lerp(float3(0.92, 1.0, 1.04), float3(1.06, 0.99, 0.90), saturate(lum * 1.5));
        col *= lerp(1, tint, 0.6 * s);
        // slow rolling bar: a soft, low-contrast brighter band crawling up the screen every ~8 s
        float roll = frac(uv.y + t / 8.0);
        col *= 1 + 0.06 * dist * exp(-pow((roll - 0.5) / 0.08, 2));
        // vignette
        col *= 1 - 0.45 * s * pow(saturate(dot(c, c) * 0.5), 1.5);
        // faint noise and a barely perceptible slow brightness drift (no flashing)
        col += (hash(px + frac(_Time.y * 7.13) * 91.7) - 0.5) * 0.025 * s;
        col *= 1 + 0.006 * s * sin(_Time.y * 4.4);
        // compensate the average darkening of scanlines + mask
        col *= 1 + 0.18 * s;
        return float4(col * bez, 1);
    }

    float4 fragBlur(v2f i) : SV_Target
    {
        float2 o = _BlurDir * _MainTex_TexelSize.xy;
        float3 a = tex2D(_MainTex, i.uv).rgb * 0.227;
        a += (tex2D(_MainTex, i.uv + o * 1.38).rgb + tex2D(_MainTex, i.uv - o * 1.38).rgb) * 0.316;
        a += (tex2D(_MainTex, i.uv + o * 3.23).rgb + tex2D(_MainTex, i.uv - o * 3.23).rgb) * 0.070;
        return float4(a, 1);
    }

    float4 fragBright(v2f i) : SV_Target
    {
        float3 c = tex2D(_MainTex, i.uv).rgb;
        float l = dot(c, float3(0.299, 0.587, 0.114));
        return float4(c * smoothstep(0.35, 0.9, l), 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragCrt
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBright
            ENDCG }
    }
}
