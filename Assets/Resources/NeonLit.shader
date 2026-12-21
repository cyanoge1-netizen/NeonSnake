Shader "AGY/NeonLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.1, 0.8, 1.0, 1.0)
        _EmissionColor ("Emission Color", Color) = (0.0, 0.4, 0.8, 1.0)
        _GridIntensity ("Grid Intensity", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 worldNormal : TEXCOORD0; float3 worldPos : TEXCOORD1; };
            fixed4 _BaseColor; fixed4 _EmissionColor; float _GridIntensity;
            v2f vert (appdata v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target {
                float3 N = normalize(i.worldNormal);
                float3 L = normalize(float3(0.45, 0.82, -0.35));
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float3 H = normalize(L + V);
                float ndotl = saturate(dot(N, L));
                float hemi = N.y * 0.5 + 0.5;
                float3 ambient = lerp(float3(0.06, 0.09, 0.16), float3(0.24, 0.30, 0.45), hemi);
                float spec = pow(saturate(dot(N, H)), 28.0) * 0.45;
                float rim = pow(1.0 - saturate(dot(N, V)), 2.6);
                float3 col = _BaseColor.rgb * (ambient + ndotl * 0.85) + _EmissionColor.rgb * (0.42 + rim * 1.15) + spec;
                if (_GridIntensity > 0.01) {
                    float2 gp = abs(frac(i.worldPos.xz * 0.5 - 0.5) - 0.5) / max(fwidth(i.worldPos.xz * 0.5), 0.0001);
                    float lineMask = 1.0 - saturate(min(gp.x, gp.y));
                    col += float3(0.0, 0.85, 1.0) * (lineMask * _GridIntensity);
                }
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
