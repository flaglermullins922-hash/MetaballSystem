Shader "MetaballLab/Surface"
{
    Properties { _Wire ("Wireframe", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Wire;
            struct VertexInput
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
            };
            struct PixelInput
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 color : COLOR;
            };
            PixelInput vert(VertexInput v)
            {
                PixelInput o;
                o.position = UnityObjectToClipPos(v.position);
                o.world = mul(unity_ObjectToWorld,v.position).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                return o;
            }
            fixed4 frag(PixelInput i) : SV_Target
            {
                float3 n=normalize(i.normal);
                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float3 key=normalize(float3(-.55,.8,-.8));
                float3 edge=normalize(float3(.8,.15,.55));
                float diffuse=saturate(dot(n,key));
                float halo=pow(1-saturate(dot(n,eye)),2.4);
                float spec=pow(saturate(dot(n,normalize(eye+key))),48);
                float3 shaded=i.color.rgb*(.24+.72*diffuse+.21*saturate(dot(n,edge)));
                shaded+=float3(.51,.86,1)*(.26*halo+.71*spec);
                float3 wire=lerp(float3(.15,.28,.40),i.color.rgb,.72);
                return fixed4(lerp(shaded,wire,_Wire),1);
            }
            ENDCG
        }
    }
}

