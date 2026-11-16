using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using RosMessageTypes.Tf2;
using TFMessage = RosMessageTypes.Tf2.TFMessageMsg;
using RosMessageTypes.Geometry;

public class TFSubscriber : MonoBehaviour
{
    private ROSConnection ros;
    
    [Header("Configurações do TF")]
    [Tooltip("O nome do frame da câmera que emite a disparidade")]
    public string targetFrame = "camera_optical_link"; 

    void Start()
    {
        ros = ROSConnection.GetOrCreateInstance();
        // Assina o tópico padrão de transformadas do ROS
        ros.Subscribe<TFMessage>("/tf", ReceiveTF);
    }

    void ReceiveTF(TFMessageMsg msg)
    {
        foreach (var tfData in msg.transforms)
        {
            if (tfData.child_frame_id == targetFrame)
            {
                var pos = tfData.transform.translation;
                var rot = tfData.transform.rotation;

                // O 'transform' aqui refere-se ao objeto do Unity
                transform.localPosition = pos.From<FLU>();
                transform.localRotation = rot.From<FLU>();
            }
        }
    }
}