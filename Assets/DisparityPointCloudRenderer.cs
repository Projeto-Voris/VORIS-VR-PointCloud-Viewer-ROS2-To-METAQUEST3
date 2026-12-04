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
}*/
// ------------------------------------------------------------------------------------------------------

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
    private List<Vector3> acumuladorDePontos;
    private List<Color32> acumuladorDeCores;
    
    // Listas exclusivas para renderização (evita alocar arrays novos com .ToArray())
    private List<Vector3> verticesParaRender;
    private List<Color32> coresParaRender;
    private int[] indices;

    private readonly object travaDeSeguranca = new object();
    private bool dadosProntosParaRenderizar = false;

    void Start()
    {
        // Pré-aloca a capacidade máxima das listas na inicialização
        acumuladorDePontos = new List<Vector3>(limiteDePontos);
        acumuladorDeCores = new List<Color32>(limiteDePontos);
        verticesParaRender = new List<Vector3>(limiteDePontos);
        coresParaRender = new List<Color32>(limiteDePontos);

        mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        // Marca a malha como dinâmica para otimizar atualizações frequentes na GPU
        mesh.MarkDynamic(); 
        GetComponent<MeshFilter>().mesh = mesh;

        ros = ROSConnection.GetOrCreateInstance();
        ros.Subscribe<PointCloud2Msg>(topicName, ReceivePointCloud);
    }

    void ReceivePointCloud(PointCloud2Msg msg)
    {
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

            // Copia para as listas de renderização reutilizando a memória já alocada
            verticesParaRender.Clear();
            verticesParaRender.AddRange(acumuladorDePontos);

            coresParaRender.Clear();
            coresParaRender.AddRange(acumuladorDeCores);

            dadosProntosParaRenderizar = true;
        }
    }

    void Update()
    {
        if (!dadosProntosParaRenderizar) return;

        lock (travaDeSeguranca)
        {
            int count = verticesParaRender.Count;
            if (count == 0)
            {
                dadosProntosParaRenderizar = false;
                return;
            }

            // Só recria o array de índices se a quantidade de pontos mudar
            bool tamanhoMudou = (indices == null || indices.Length != count);
            if (tamanhoMudou)
            {
                indices = new int[count];
                for (int i = 0; i < count; i++)
                {
                    indices[i] = i;
                }
                // Só limpa a malha quando o tamanho do buffer realmente muda
                mesh.Clear();
            }

            // Atualiza os buffers existentes sem destruir a malha (elimina o LargeAllocation)
            mesh.SetVertices(verticesParaRender);
            mesh.SetColors(coresParaRender);
            
            if (tamanhoMudou)
            {
                mesh.SetIndices(indices, MeshTopology.Points, 0);
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));
            }

            dadosProntosParaRenderizar = false;
        }
    }
}*/

//------------------------------------------------------------------------------------------------------------------------------
using UnityEngine;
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

    [Tooltip("Tamanho fixo do buffer circular na GPU")]
    public int limiteDePontos = 50000; 

    [Range(1, 10)]
    [Tooltip("Pula pixels para economizar memória (1 = 100% dos pontos, 2 = 50%)")]
    public int passoAmostragem = 2; 

    private Mesh mesh;
    
    // Arrays de tamanho fixo (alocados UMA única vez no Start -> GC Alloc = 0 B)
    private Vector3[] bufferPontos;
    private Color32[] bufferCores;
    private int[] indices;

    private int indiceEscrita = 0;
    private int totalPontosValidos = 0;

    private readonly object travaDeSeguranca = new object();
    private bool dadosProntosParaRenderizar = false;

    // teste para ver se consigo deixar ainda mais rápido 
    [Header("Configurações de Performance")]
    [Tooltip("Quantas vezes por segundo a malha é enviada para a GPU")]
    public float taxaAtualizacaoHz = 20f;
    private float tempoProximaAtualizacao = 0f;

    void Start()
    {
        // Aloca toda a memória necessária uma única vez
        bufferPontos = new Vector3[limiteDePontos];
        bufferCores = new Color32[limiteDePontos];
        indices = new int[limiteDePontos];

        for (int i = 0; i < limiteDePontos; i++)
        {
            indices[i] = i;
        }

        mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.MarkDynamic();
        
        // Já inicializa a malha com a capacidade total fixa
        mesh.vertices = bufferPontos;
        mesh.colors32 = bufferCores;
        mesh.SetIndices(indices, MeshTopology.Points, 0);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));

        GetComponent<MeshFilter>().mesh = mesh;

        ros = ROSConnection.GetOrCreateInstance();
        ros.Subscribe<PointCloud2Msg>(topicName, ReceivePointCloud);
    }

    void ReceivePointCloud(PointCloud2Msg msg)
    {
        lock (travaDeSeguranca)
        {
            if (!acumularPontos)
            {
                // Se não acumula, limpa zerando os pontos não utilizados e reinicia o ponteiro
                Array.Clear(bufferPontos, 0, limiteDePontos);
                indiceEscrita = 0;
                totalPontosValidos = 0;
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

                // Escreve direto na posição atual do buffer circular (O(1) - instantâneo)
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

                // Avança o ponteiro circular; se chegar no fim, volta para o 0 sobrescrevendo os mais antigos
                indiceEscrita = (indiceEscrita + 1) % limiteDePontos;
                if (totalPontosValidos < limiteDePontos) totalPontosValidos++;
            }

            dadosProntosParaRenderizar = true;
        }
    }


    // teste para ver se consigo deixar ainda mais rápido
    void Update()
    {
        if (!dadosProntosParaRenderizar || Time.time < tempoProximaAtualizacao) return;

        lock (travaDeSeguranca)
        {
            // Apenas envia os dados atualizados para o buffer já existente na GPU
            mesh.vertices = bufferPontos;
            mesh.colors32 = bufferCores;
            dadosProntosParaRenderizar = false;
        }
    }

    /*void Update()
    {
        if (!dadosProntosParaRenderizar) return;

        lock (travaDeSeguranca)
        {
            // Apenas envia os dados atualizados para o buffer já existente na GPU
            mesh.vertices = bufferPontos;
            mesh.colors32 = bufferCores;
            dadosProntosParaRenderizar = false;
        }
    }*/
}