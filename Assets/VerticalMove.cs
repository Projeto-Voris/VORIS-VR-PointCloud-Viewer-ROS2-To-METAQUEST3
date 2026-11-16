using UnityEngine;
using UnityEngine.InputSystem;

public class VerticalMove : MonoBehaviour
{
    public InputActionReference stick;   // arraste XRI RightHand Locomotion/Turn
    public float speed = 0.5f;
    public float deadZone = 0.15f;
    float timer;

    void Start()
    {
        Debug.Log("VerticalMove: script iniciado. stick = " + (stick != null && stick.action != null ? stick.action.name : "NÃO ATRIBUÍDO"));
        foreach (var d in InputSystem.devices)
            Debug.Log("Dispositivo: " + d.name + " (" + d.layout + ")");
    }

    void Update()
    {
        float dir = 0f;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.qKey.isPressed) dir = 1f;
            if (Keyboard.current.eKey.isPressed) dir = -1f;
        }

        if (stick != null && stick.action != null)
        {
            float y = stick.action.ReadValue<Vector2>().y;
            if (Mathf.Abs(y) > deadZone) dir = y;

            timer += Time.deltaTime;
            if (timer > 1f)
            {
                timer = 0f;
                Debug.Log("stick enabled = " + stick.action.enabled + ", valor = " + stick.action.ReadValue<Vector2>());
            }
        }

        if (dir != 0f)
        {
            transform.position += Vector3.up * dir * speed * Time.deltaTime;
            Physics.SyncTransforms();
        }
    }
}