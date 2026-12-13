using UnityEngine;
using UnityEngine.InputSystem;

public class Agacharse : MonoBehaviour
{
    public float alturaAgachado = 0.4f;

    void Awake()
    {
        if (TryGetComponent<PlayerController>(out _))
            enabled = false;
    }

    void Update()
    {
        if (Keyboard.current == null)
            return;

        transform.localScale = Keyboard.current.leftCtrlKey.isPressed
            ? Vector3.one * alturaAgachado
            : Vector3.one;
    }
}
