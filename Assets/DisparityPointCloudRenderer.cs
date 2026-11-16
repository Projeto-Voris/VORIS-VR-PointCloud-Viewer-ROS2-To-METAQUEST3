/*using UnityEngine;
using System;
using System.Collections.Generic;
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

    [Tooltip("Reduzido para evitar crash na GPU/D3D11 no Meta Quest 3")]
    public int limiteDePontos = 50000; 

    [Range(1, 10)]
    [Tooltip("Pula pixels para economizar memória (1 = 100% dos pontos, 2 = 50%)")]
    public int passoAmostragem = 2; 

    private Mesh mesh;
    private List<Vector3> acumuladorDePontos = new List<Vector3>();
    private List<Color32> acumuladorDeCores = new List<Color32>();
    private int[] indices;

    void Start()
    {
        mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        GetComponent<MeshFilter>().mesh = mesh;

        ros = ROSConnection.GetOrCreateInstance();
        ros.Subscribe<PointCloud2Msg>(topicName, ReceivePointCloud);
    }

    void ReceivePointCloud(PointCloud2Msg msg)
    {
        if (!acumularPontos)
        {
            acumuladorDePontos.Clear();
            acumuladorDeCores.Clear();
        }

        int numPoints = (int)(msg.data.Length / msg.point_step);
        
        int xOffset = -1, yOffset = -1, zOffset = -1, rgbOffset = -1;

        // Mapeia os offsets da mensagem do ROS
        for (int f = 0; f < msg.fields.Length; f++)
        {
            string name = msg.fields[f].name;
            if (name == "x") xOffset = (int)msg.fields[f].offset;
            else if (name == "y") yOffset = (int)msg.fields[f].offset;
            else if (name == "z") zOffset = (int)msg.fields[f].offset;
            else if (name == "rgb" || name == "rgba") rgbOffset = (int)msg.fields[f].offset;
        }

        for (int i = 0; i < numPoints; i += passoAmostragem)
        {
            int baseIndex = i * (int)msg.point_step;

            float rosX = BitConverter.ToSingle(msg.data, baseIndex + xOffset);
            float rosY = BitConverter.ToSingle(msg.data, baseIndex + yOffset);
            float rosZ = BitConverter.ToSingle(msg.data, baseIndex + zOffset);

            // Trava anti-NaN e infinito
            if (float.IsNaN(rosX) || float.IsNaN(rosY) || float.IsNaN(rosZ) ||
                float.IsInfinity(rosX) || float.IsInfinity(rosY) || float.IsInfinity(rosZ))
            {
                continue;
            }

            // Adiciona coordenada no formato do Unity
            acumuladorDePontos.Add(new Vector3(rosX, -rosY, rosZ));
            acumuladorDePontos.Add(new Vector3(-rosY, rosZ, rosX));

            // Extrai a cor RGB da câmera ou gera o gradiente
            if (rgbOffset != -1)
            {
                byte b = msg.data[baseIndex + rgbOffset];
                byte g = msg.data[baseIndex + rgbOffset + 1];
                byte r = msg.data[baseIndex + rgbOffset + 2];
                acumuladorDeCores.Add(new Color32(r, g, b, 255));
            }
            else
            {
                float t = Mathf.Clamp01(rosZ / 5.0f);
                acumuladorDeCores.Add(Color.Lerp(Color.red, Color.blue, t));
            }
        }

        // Mantém o limite rígido cortando pontos e cores antigos juntos
        if (acumuladorDePontos.Count > limiteDePontos)
        {
            int excesso = acumuladorDePontos.Count - limiteDePontos;
            acumuladorDePontos.RemoveRange(0, excesso);
            acumuladorDeCores.RemoveRange(0, excesso);
        }

        Vector3[] vertices = acumuladorDePontos.ToArray();
        Color32[] cores = acumuladorDeCores.ToArray();

        // Otimização do chefe: Só recria o array de índices se o tamanho mudar
        if (indices == null || indices.Length != vertices.Length)
        {
            indices = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                indices[i] = i;
            }
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.colors32 = cores;
        mesh.SetIndices(indices, MeshTopology.Points, 0);
        
        // Correção do chefe: Força limites gigantes para o Unity nunca ocultar a nuvem no VR
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));
    }
}*/

//------------------------------------------------------------------------------------------------------------

using UnityEngine;
using System;
using System.Collections.Generic;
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

    [Tooltip("Reduzido para evitar crash na GPU/D3D11 no Meta Quest 3")]
    public int limiteDePontos = 50000; 

    [Range(1, 10)]
    [Tooltip("Pula pixels para economizar memória (1 = 100% dos pontos, 2 = 50%)")]
    public int passoAmostragem = 2; 

    private Mesh mesh;
    private List<Vector3> acumuladorDePontos = new List<Vector3>();

    private List<Color32> acumuladorDeCores = new List<Color32>();
    private int[] indices;

    // --- VARIÁVEIS DE SEGURANÇA CONTRA TRAVAMENTOS (THREAD SAFETY) ---
    private readonly object travaDeSeguranca = new object();
    private bool dadosProntosParaRenderizar = false;
    private Vector3[] verticesParaGPU;
    private Color32[] coresParaGPU;

    void Start()
    {
        mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        GetComponent<MeshFilter>().mesh = mesh;

        ros = ROSConnection.GetOrCreateInstance();
        ros.Subscribe<PointCloud2Msg>(topicName, ReceivePointCloud);
    }

    // 1. Recebe e acumula os pontos na rede (Background Thread)
    void ReceivePointCloud(PointCloud2Msg msg)
    {
        // Tranca a lista para evitar conflito com a imagem na tela
        lock (travaDeSeguranca)
        {
            if (!acumularPontos)
            {
                acumuladorDePontos.Clear();
                acumuladorDeCores.Clear();
            }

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

            for (int i = 0; i < numPoints; i += passoAmostragem)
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

                acumuladorDePontos.Add(new Vector3(rosX, -rosY, rosZ));
                //acumuladorDePontos.Add(new Vector3(rosY, rosZ, -rosX));

                if (rgbOffset != -1)
                {
                    byte b = msg.data[baseIndex + rgbOffset];
                    byte g = msg.data[baseIndex + rgbOffset + 1];
                    byte r = msg.data[baseIndex + rgbOffset + 2];
                    acumuladorDeCores.Add(new Color32(r, g, b, 255));
                }
                else
                {
                    float t = Mathf.Clamp01(rosZ / 5.0f);
                    acumuladorDeCores.Add(Color.Lerp(Color.red, Color.blue, t));
                }
            }

            if (acumuladorDePontos.Count > limiteDePontos)
            {
                int excesso = acumuladorDePontos.Count - limiteDePontos;
                acumuladorDePontos.RemoveRange(0, excesso);
                acumuladorDeCores.RemoveRange(0, excesso);
            }

            // Prepara cópias exatas e avisa o Unity que os dados estão prontos
            verticesParaGPU = acumuladorDePontos.ToArray();
            coresParaGPU = acumuladorDeCores.ToArray();
            dadosProntosParaRenderizar = true;
        }
    }

    // 2. Desenha os gráficos no ecrã com segurança (Main Thread)
    void Update()
    {
        if (!dadosProntosParaRenderizar) return;

        Vector3[] verticesAtuais;
        Color32[] coresAtuais;

        // Pega os dados acumulados rapidamente
        lock (travaDeSeguranca)
        {
            verticesAtuais = verticesParaGPU;
            coresAtuais = coresParaGPU;
            dadosProntosParaRenderizar = false;
        }

        if (verticesAtuais == null || verticesAtuais.Length == 0) return;

        if (indices == null || indices.Length != verticesAtuais.Length)
        {
            indices = new int[verticesAtuais.Length];
            for (int i = 0; i < verticesAtuais.Length; i++)
            {
                indices[i] = i;
            }
        }

        mesh.Clear();
        mesh.vertices = verticesAtuais;
        mesh.colors32 = coresAtuais;
        mesh.SetIndices(indices, MeshTopology.Points, 0);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));
    }
}