Shader "Bichera/Skybox Nublado"
{
    Properties
    {
        _CloudLight ("Nubes iluminadas", Color) = (0.77, 0.79, 0.81, 1)
        _CloudShade ("Nubes densas", Color) = (0.47, 0.51, 0.56, 1)
        _Horizon ("Horizonte", Color) = (0.70, 0.73, 0.76, 1)
        _Ground ("Bajo el horizonte", Color) = (0.47, 0.50, 0.52, 1)
        _CloudScale ("Escala de las nubes", Range(0.5, 5)) = 1.6
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _CloudLight, _CloudShade, _Horizon, _Ground;
            float _CloudScale;

            struct Attributes
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Interpolators Vert(Attributes input)
            {
                Interpolators output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.position);
                output.direction = input.position.xyz;
                return output;
            }

            float Hash(float2 samplePosition)
            {
                float3 value = frac(float3(samplePosition.x, samplePosition.y, samplePosition.x) * 0.1031);
                value += dot(value, value.yzx + 33.33);
                return frac((value.x + value.y) * value.z);
            }

            float Noise(float2 samplePosition)
            {
                float2 cell = floor(samplePosition);
                float2 weight = frac(samplePosition);
                weight = weight * weight * (3.0 - 2.0 * weight);
                return lerp(
                    lerp(Hash(cell), Hash(cell + float2(1, 0)), weight.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1.0), weight.x),
                    weight.y);
            }

            float Clouds(float2 samplePosition)
            {
                float layers = 0.0;
                float amplitude = 0.52;
                const float2x2 octave = float2x2(1.72, -1.19, 1.19, 1.72);
                [unroll]
                for (int i = 0; i < 5; i++)
                {
                    layers += amplitude * Noise(samplePosition);
                    samplePosition = mul(octave, samplePosition) + float2(4.8, 1.3);
                    amplitude *= 0.48;
                }
                return layers;
            }

            half4 Frag(Interpolators input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float elevation = max(direction.y, 0.0);
                float2 plane = direction.xz * _CloudScale / (0.37 + elevation);
                plane = plane * float2(1.05, 1.42) + float2(14.1, 7.6);

                float broad = Clouds(plane);
                float detail = Noise(plane * 5.0 + 7.0);
                float density = smoothstep(0.26, 0.73, broad * 0.89 + detail * 0.11);
                float3 sky = lerp(_CloudLight.rgb, _CloudShade.rgb, density);
                float haze = 1.0 - smoothstep(0.015, 0.53, elevation);
                sky = lerp(sky, _Horizon.rgb, haze * 0.94);
                float horizonBlend = smoothstep(-0.26, 0.0, direction.y);
                return half4(lerp(_Ground.rgb, sky, horizonBlend), 1.0);
            }
            ENDCG
        }
    }
}
