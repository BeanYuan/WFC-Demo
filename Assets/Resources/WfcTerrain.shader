// Top colour above _Lip (UV x = depth below the rim on terrain meshes, upward faces elsewhere), side colour below.
Shader "WFC/Terrain"
{
    Properties
    {
        _Color ("Top", Color) = (1,1,1,1)
        _SideColor ("Side", Color) = (.8,.8,.8,1)
        _Lip ("Top colour spill onto sides", Float) = 0
        _Crease ("Darkening down each step", Range(0,1)) = 0
        _Base ("Darkening toward sea level", Range(0,1)) = 0
        _Rise ("Height for full brightness", Float) = 20
        _Wrap ("Light wrap", Range(0,1)) = .35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Wrapped vertex:vert fullforwardshadows addshadow
        #pragma target 3.0

        fixed4 _Color, _SideColor;
        float _Lip, _Crease, _Base, _Rise, _Wrap;

        struct Input { float3 worldPos; float3 worldNormal; float below; };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.below = v.texcoord.x;
        }

        half4 LightingWrapped(SurfaceOutput s, half3 lightDir, half atten)
        {
            half diffuse = saturate((dot(s.Normal, lightDir) + _Wrap) / (1 + _Wrap));
            return half4(s.Albedo * _LightColor0.rgb * diffuse * atten, 1);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float height = saturate(IN.worldPos.y / _Rise);
            fixed3 c;
            bool top = _Lip > 0 ? IN.below < _Lip : IN.worldNormal.y > .5;
            if (top)
            {
                c = _Color.rgb * lerp(.93, 1.05, height);
                if (IN.worldNormal.y <= .5) c *= .82;
            }
            else
            {
                c = _SideColor.rgb;
                c *= 1 - _Crease * saturate((IN.below - _Lip) / 1.6);
                c *= lerp(1 - _Base, 1, height);
            }
            o.Albedo = c;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
