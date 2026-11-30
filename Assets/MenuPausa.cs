using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-100)]
public class MenuPausa : MonoBehaviour
{
    [SerializeField] private GameObject panelPausa;
    [SerializeField] private GameObject botonContinuar;
    [SerializeField] private Behaviour[] controlesJugador;

    private bool enPausa;
    private float escalaTiempoAnterior;
    private CursorLockMode bloqueoAnterior;
    private bool cursorVisibleAntes;
    private bool audioPausadoAntes;
    private bool[] controlesActivosAntes;

    private void Awake()
    {
        controlesActivosAntes = new bool[controlesJugador.Length];
        panelPausa.SetActive(false);
    }

    private void Update()
    {
        Keyboard teclado = Keyboard.current;
        if (teclado == null || (!teclado.pKey.wasPressedThisFrame && !teclado.escapeKey.wasPressedThisFrame))
            return;

        if (enPausa)
            Continuar();
        else
            Pausar();
    }

    private void Pausar()
    {
        escalaTiempoAnterior = Time.timeScale;
        bloqueoAnterior = Cursor.lockState;
        cursorVisibleAntes = Cursor.visible;
        audioPausadoAntes = AudioListener.pause;

        for (int i = 0; i < controlesJugador.Length; i++)
        {
            Behaviour control = controlesJugador[i];
            if (control == null)
                continue;

            controlesActivosAntes[i] = control.enabled;
            control.enabled = false;
        }

        enPausa = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        panelPausa.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(botonContinuar);
    }

    public void Continuar()
    {
        if (!enPausa)
            return;

        enPausa = false;
        EventSystem.current?.SetSelectedGameObject(null);
        panelPausa.SetActive(false);
        Time.timeScale = escalaTiempoAnterior;
        AudioListener.pause = audioPausadoAntes;
        Cursor.lockState = bloqueoAnterior;
        Cursor.visible = cursorVisibleAntes;

        for (int i = 0; i < controlesJugador.Length; i++)
        {
            Behaviour control = controlesJugador[i];
            if (control != null)
                control.enabled = controlesActivosAntes[i];
        }
    }

    public void VolverAlMenuPrincipal()
    {
        Continuar();
        SceneManager.LoadScene(MenuPrincipal.EscenaInicio);
    }

    private void OnDisable()
    {
        Continuar();
    }
}
