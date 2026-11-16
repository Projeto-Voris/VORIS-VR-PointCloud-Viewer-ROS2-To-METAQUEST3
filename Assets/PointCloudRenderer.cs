using UnityEngine;
using System;
using System.Collections.Generic;
using Unity.Robotics.ROSTCPConnector;
using PointCloud2Msg = RosMessageTypes.Sensor.PointCloud2Msg;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PointCloudRenderer : MonoBehaviour
{
    private ROSConnection ros;

    [Header("Configurações do ROS 2")]
    public string topicName = "/Passive/slam/pointcloud";

    [Header("Configurações de Acúmulo e Segurança")]
    public bool acumularPontos = true;
    
    [Tooltip("Reduzido para 40 mil para evitar crash na GPU (D3D11)")]
    public int limiteDePontos = 40000; 

    [Tooltip("Distância mínima entre pontos para evitar lotar a memória com pontos repetidos")]
    public float distanciaMinimaEntrePontos = 0.05f; 

    private Mesh mesh;
    private List<Vector3> acumuladorDePontos = new List<Vector3>();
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
        }

        int numPoints = (int)(msg.data.Length / msg.point_step);
        
        int xOffset = (int)msg.fields[0].offset;
        int yOffset = (int)msg.fields[1].offset;
        int zOffset = (int)msg.fields[2].offset;

        for (int i = 0; i < numPoints; i++)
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

            Vector3 novoPonto = new Vector3(rosX, -rosY, rosZ);

            // Filtro opcional: Só adiciona se estiver a uma certa distância de um ponto já existente 
            // (ajuda a poupar muita memória da GPU)
            acumuladorDePontos.Add(novoPonto);
        }

        // Garante que o limite rigido de segurança não seja ultrapassado
        if (acumuladorDePontos.Count > limiteDePontos)
        {
            acumuladorDePontos.RemoveRange(0, acumuladorDePontos.Count - limiteDePontos);
        }

        Vector3[] vertices = acumuladorDePontos.ToArray();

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
        mesh.SetIndices(indices, MeshTopology.Points, 0);
        
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(10000f, 10000f, 10000f));
    }
}