// Unlit apart from shadows, so it matches the background; beach and foam come from the shore distance map.
Shader "WFC/Sea"
{
    Properties
    {
        _Color ("Open sea", Color) = (.56,.63,.67,1)
        _Shallow ("Shallow water", Color) = (.62,.69,.71,1)
        _Sand ("Beach", Color) = (.78,.68,.52,1)
        _Foam ("Foam", Color) = (.95,.95,.93,1)
        _Shadow ("Shadow tint", Color) = (.62,.64,.72,1)
        _Field ("Shore distance", 2D) = "white" {}
        _FieldRect ("Field rect (x, z, width, depth)", Vector) = (0,0,1,1)
        _FieldScale ("Field value scale", Float) = 1
        _Beach ("Beach width", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Sea fullforwardshadows noambient noforwardadd
        #pragma target 3.0

        fixed4 _Color, _Shallow, _Sand, _Foam, _Shadow;
        sampler2D _Field;
        float4 _FieldRect;
        float _FieldScale, _Beach;

        struct Input { float3 worldPos; };

        half4 LightingSea(SurfaceOutput s, half3 lightDir, half atten)
        {
            return half4(s.Albedo * lerp(_Shadow.rgb, 1, atten), 1);
        }

        float Band(float d, float at, float width)
        {
            float edge = fwidth(d) + .02;
            return smoothstep(width + edge, width, abs(d - at));
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 p = IN.worldPos.xz;
            float2 uv = (p - _FieldRect.xy) / _FieldRect.zw;
            float d = tex2D(_Field, uv).r * _FieldScale;
            float wobble = sin(p.x * .55 + p.y * .25) * .22 + sin(p.y * .9 - p.x * .4) * .14 + sin(p.x * 1.9 + p.y * 1.3) * .05;
            d += wobble;
            float edge = fwidth(d) + .02;

            fixed3 water = lerp(_Shallow.rgb, _Color.rgb, smoothstep(_Beach, _Beach + 7, d));
            fixed3 c = water;
            float wet = smoothstep(_Beach + edge, _Beach - edge, d);
            fixed3 sand = lerp(_Sand.rgb, _Sand.rgb * .86, smoothstep(_Beach - .5, _Beach, d));
            c = lerp(c, sand, wet);

            float lap = Band(d, _Beach + .55, .13);
            float swell = Band(d, _Beach + 2.4 + sin(p.x * .3) * .3, .09);
            swell *= smoothstep(-.2, .4, sin(p.x * .8 + p.y * .5) + sin(p.y * 1.7) * .5);
            c = lerp(c, _Foam.rgb, saturate(lap + swell * .7));
            o.Albedo = c;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
