Shader "BizarreBrigade/BulletTimeGrayscaleRipple"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _CenterUV ("Center UV", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Effect Radius", Float) = 0.0
        _RingWidth ("Wavefront Ring Width", Float) = 0.045
        _Intensity ("Desaturate Strength", Range(0, 1)) = 1.0
        _RingColor ("Wavefront Glow Color", Color) = (0.35, 0.95, 1.0, 1.0)
        _Distort ("Ring Distortion", Float) = 0.014
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _CenterUV;
            float _Radius;
            float _RingWidth;
            float _Intensity;
            fixed4 _RingColor;
            float _Distort;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Intensity <= 0.001 || _Radius <= 0.001)
                {
                    return tex2D(_MainTex, i.uv);
                }

                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 rawDelta = i.uv - _CenterUV.xy;
                float2 aspectDelta = float2(rawDelta.x * aspect, rawDelta.y);
                float dist = length(aspectDelta);
                float2 dirUV = dist > 0.0001 ? normalize(rawDelta) : float2(0.0, 0.0);

                // Subtle spatial shockwave distortion right along the moving perimeter
                float ringFactor = exp(-pow((dist - _Radius) / max(0.005, _RingWidth), 2.0));
                float2 sampleUV = i.uv - dirUV * (_Distort * ringFactor * _Intensity);
                fixed4 col = tex2D(_MainTex, saturate(sampleUV));

                // Inside the expanding/retracting domain -> high-contrast stylized monochrome
                float insideMask = 1.0 - smoothstep(_Radius - _RingWidth * 0.45, _Radius + _RingWidth * 0.15, dist);
                float luma = dot(col.rgb, float3(0.299, 0.587, 0.114));
                // Crisp ZZZ-inspired contrast curve so black-and-white silhouettes stay razor-sharp
                float contrastLuma = saturate((luma - 0.5) * 1.24 + 0.52);
                float3 mono = float3(contrastLuma, contrastLuma, contrastLuma);

                float3 finalRgb = lerp(col.rgb, mono, insideMask * _Intensity);
                // Bright cyan-white energy ring along the domain boundary
                finalRgb += _RingColor.rgb * (ringFactor * 0.85 * _Intensity);

                return fixed4(saturate(finalRgb), col.a);
            }
            ENDCG
        }
    }
}
