Shader "Custom/DualCameraComposite"
{
    Properties
    {
        _MainTex ("Main Texture", 2D) = "white" {}
        _Layer1Tex ("Layer 1 Texture", 2D) = "white" {}
        _Layer2Tex ("Layer 2 Texture", 2D) = "white" {}
        _Layer1Alpha ("Layer 1 Alpha", Range(0, 1)) = 0.5
        _Layer2Alpha ("Layer 2 Alpha", Range(0, 1)) = 0.5
    }
    
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        
        ZWrite Off
        ZTest Always
        Cull Off
        
        Pass
        {
            Name "CompositePass"
            
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0
            
            #include "UnityCG.cginc"
            
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            
            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            
            sampler2D _MainTex;
            sampler2D _Layer1Tex;
            sampler2D _Layer2Tex;
            float4 _MainTex_ST;
            float _Layer1Alpha;
            float _Layer2Alpha;
            
            v2f vert (appdata v)
            {
                v2f o;
                
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                
                return o;
            }
            
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                
                // 各レイヤーのカラーをサンプリング
                fixed4 baseColor = tex2D(_MainTex, i.uv);
                fixed4 layer1Color = tex2D(_Layer1Tex, i.uv);
                fixed4 layer2Color = tex2D(_Layer2Tex, i.uv);
                
                // 両レイヤーの有効なアルファ値を計算
                float alpha1 = (layer1Color.a > 0.01) ? _Layer1Alpha : 0.0;
                float alpha2 = (layer2Color.a > 0.01) ? _Layer2Alpha : 0.0;
    
                // 加重平均で合成
                float totalAlpha = alpha1 + alpha2;
                fixed3 result;
    
                if (totalAlpha > 0.0)
                {
                    // 両方のレイヤーをベースカラーに対して均等に合成
                    fixed3 blendedLayers = (layer1Color.rgb * alpha1 + layer2Color.rgb * alpha2) / totalAlpha;
                    result = lerp(baseColor.rgb, blendedLayers, totalAlpha);
                }
                else
                {
                    result = baseColor.rgb;
                }
    
                return fixed4(result, 1.0);
            }
            ENDCG
        }
    }
    
    Fallback "Unlit/Texture"
}