using UnityEngine;
using UnityEngine.Rendering;
using System;
using Unity.Robotics.ROSTCPConnector;
using PointCloud2Msg = RosMessageTypes.Sensor.PointCloud2Msg;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class DisparityPointCloudRenderer : MonoBehaviour
{
    private ROSConnection ros;

    [Header("Configurações do ROS 2")]
    public string topicName = "/Passive/disparity/pointcloud_reliable";

    [Header("Configurações de Acúmulo e Segurança")]
    public bool acumularPontos = true;

    [Tooltip("Tamanho máximo do buffer circular na GPU")]
    public int limiteDePontos = 50000;

    [Range(1, 10)]
    [Tooltip("Pula pixels para economizar memória (1 = 100% dos pontos, 2 = 50%)")]
    public int passoAmostragem = 1;

    [Header("Configurações de Performance")]
    [Tooltip("Quantas vezes por segundo a malha é enviada para a GPU")]
    public float taxaAtualizacaoHz = 15f;

    private Mesh mesh;
    private Vector3[] bufferPontos;
    private Color32[] bufferCores;
    private int[] indices;

    private int indiceEscrita = 0;
    private int totalPontosValidos = 0;
    private float tempoProximaAtualizacao = 0f;

    private readonly object travaDeSeguranca = new object();
    private volatile bool dadosProntosParaRenderizar = false;

    private const MeshUpdateFlags FlagsOtimizadas =
        MeshUpdateFlags.DontRecalculateBounds |
        MeshUpdateFlags.DontValidateIndices |
        MeshUpdateFlags.DontNotifyMeshUsers;

    void Start()
    {
        bufferPontos = new Vector3[limiteDePontos];
        bufferCores = new Color32[limiteDePontos];
        indices = new int[limiteDePontos];

        for (int i = 0; i < limiteDePontos; i++)
        {
            indices[i] = i;
        }

        mesh = new Mesh();
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.MarkDynamic();

        mesh.SetVertices(bufferPontos, 0, limiteDePontos, FlagsOtimizadas);
        mesh.SetColors(bufferCores, 0, limiteDePontos, FlagsOtimizadas);
        mesh.SetIndices(indices, MeshTopology.Points, 0, false);
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0, MeshTopology.Points), FlagsOtimizadas);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));

        GetComponent<MeshFilter>().mesh = mesh;

        ros = ROSConnection.GetOrCreateInstance();
        ros.Subscribe<PointCloud2Msg>(topicName, ReceivePointCloud);
    }

    void ReceivePointCloud(PointCloud2Msg msg)
    {
        // Se não está acumulando e já existe um frame aguardando renderização, evita gastar CPU decodificando
        if (!acumularPontos && dadosProntosParaRenderizar) return;

        int numPoints = (int)(msg.data.Length / msg.point_step);
        int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;

        for (int f = 0; f < msg.fields.Length; f++)
        {
            string name = msg.fields[f].name;
            if (name == "x") xOffset = (int)msg.fields[f].offset;
            else if (name == "y") yOffset = (int)msg.fields[f].offset;
            else if (name == "z") zOffset = (int)msg.fields[f].offset;
            else if (name == "rgb" || name == "rgba") rgbOffset = (int)msg.fields[f].offset;
        }

        if (xOffset == -1 || yOffset == -1 || zOffset == -1) return;

        int passoSeguro = Mathf.Max(1, passoAmostragem);

        lock (travaDeSeguranca)
        {
            if (!acumularPontos)
            {
                // Basta zerar os ponteiros; a GPU só desenhará até totalPontosValidos
                indiceEscrita = 0;
                totalPontosValidos = 0;
            }

            for (int i = 0; i < numPoints; i += passoSeguro)
            {
                int baseIndex = i * (int)msg.point_step;

                float rosX = BitConverter.ToSingle(msg.data, baseIndex + xOffset);
                float rosY = BitConverter.ToSingle(msg.data, baseIndex + yOffset);
                float rosZ = BitConverter.ToSingle(msg.data, baseIndex + zOffset);

                if (float.IsNaN(rosX) || float.IsNaN(rosY) || float.IsNaN(rosZ) ||
                    float.IsInfinity(rosX) || float.IsInfinity(rosY) || float.IsInfinity(rosZ))
                {
                    continue;
                }

                bufferPontos[indiceEscrita] = new Vector3(rosX, -rosY, rosZ);

                if (rgbOffset != -1)
                {
                    byte b = msg.data[baseIndex + rgbOffset];
                    byte g = msg.data[baseIndex + rgbOffset + 1];
                    byte r = msg.data[baseIndex + rgbOffset + 2];
                    bufferCores[indiceEscrita] = new Color32(r, g, b, 255);
                }
                else
                {
                    float t = Mathf.Clamp01(rosZ / 5.0f);
                    bufferCores[indiceEscrita] = Color.Lerp(Color.red, Color.blue, t);
                }

                indiceEscrita = (indiceEscrita + 1) % limiteDePontos;
                if (totalPontosValidos < limiteDePontos) totalPontosValidos++;
            }

            dadosProntosParaRenderizar = true;
        }
    }

    void Update()
    {
        if (!dadosProntosParaRenderizar || Time.time < tempoProximaAtualizacao) return;

        float hzSeguro = Mathf.Max(0.5f, taxaAtualizacaoHz);
        tempoProximaAtualizacao = Time.time + (1f / hzSeguro);

        lock (travaDeSeguranca)
        {
            int count = totalPontosValidos;

            if (count > 0)
            {
                mesh.SetVertices(bufferPontos, 0, count, FlagsOtimizadas);
                mesh.SetColors(bufferCores, 0, count, FlagsOtimizadas);
            }

            mesh.SetSubMesh(0, new SubMeshDescriptor(0, count, MeshTopology.Points), FlagsOtimizadas);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));
            dadosProntosParaRenderizar = false;
        }
    }

    public void LimparNuvem()
    {
        lock (travaDeSeguranca)
        {
            indiceEscrita = 0;
            totalPontosValidos = 0;
            dadosProntosParaRenderizar = true;
        }
    }
}