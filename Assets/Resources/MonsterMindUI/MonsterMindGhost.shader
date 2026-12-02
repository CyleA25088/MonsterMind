// See-through copy of a building part: soft shaded colour at low opacity, no depth writes.
// Used to fade out buildings standing in front of the one under the mouse. Works in Built-in and URP.
Shader "MonsterMind/Ghost"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 0.3)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float l = 0.65 + 0.35 * saturate(dot(normalize(i.n), normalize(float3(0.4, 0.8, -0.3))));
                return fixed4(_Color.rgb * l, _Color.a);
            }
            ENDCG
        }
    }
}
