Shader "Hidden/Hidano/RuntimeDisplaySelector/NoFlipBlit"
{
    // KlakSpout の Blit シェーダ (Klak.Spout/Internal/Blit.shader) と同じ 4 パス構成を、
    // すべて「V-flip 無し」の頂点シェーダに置き換えたもの。
    //
    // KlakSpout の Blitter.Blit (Texture / Camera capture 経路) は本シェーダのパス 0/1 を呼ぶ。
    // 標準 KlakSpout シェーダではパス 0/1 が V-flip 有り (= 入力 Unity Y-up を Spout Y-down へ変換) だが、
    // 本パッケージの Built-in Render Pipeline フォールバック (BuiltinCameraCaptureProxy) では
    // Camera.targetTexture 経由で内部 RT に直接書き込む構成のため、Unity 内部 GPU memory レイアウトの
    // 都合で実際の pixel(0,0) は既に DX 慣例 (top-left) になっており、KlakSpout 標準の V-flip を適用すると
    // OBS 側で上下反転して見える。本シェーダで V-flip を打ち消すことで正立方向に届けられる。
    //
    // パス番号は KlakSpout 側コード (Blitter.Blit / BlitVFlip) との互換性のため標準と同じ意味付け:
    //   pass 0: keepAlpha=true 経路 (Blit)
    //   pass 1: keepAlpha=false 経路 (Blit、alpha を 1 に置換)
    //   pass 2: keepAlpha=true 経路 (BlitVFlip 用、本パッケージでは使用しない)
    //   pass 3: keepAlpha=false 経路 (BlitVFlip 用、本パッケージでは使用しない)
    //
    // 参考: Klak.Spout/Internal/Blit.shader (KlakSpout 同梱)。
    Properties
    {
        _MainTex("", 2D) = "white" {}
    }

    CGINCLUDE

    #include "UnityCG.cginc"

    sampler2D _MainTex;

    void Vertex(float4 position : POSITION,
                float2 texCoord : TEXCOORD0,
                out float4 outPosition : SV_Position,
                out float2 outTexCoord : TEXCOORD0)
    {
        outPosition = UnityObjectToClipPos(position);
        outTexCoord = texCoord;
    }

    float4 BlitSimple(float4 position : SV_Position,
                      float2 texCoord : TEXCOORD0) : SV_Target
    {
        return tex2D(_MainTex, texCoord);
    }

    float4 BlitClearAlpha(float4 position : SV_Position,
                          float2 texCoord : TEXCOORD0) : SV_Target
    {
        return float4(tex2D(_MainTex, texCoord).rgb, 1);
    }

    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment BlitSimple
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment BlitClearAlpha
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment BlitSimple
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment BlitClearAlpha
            ENDCG
        }
    }
}
