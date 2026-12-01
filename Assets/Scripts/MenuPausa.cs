using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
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
    private bool modoMuerte;
    private UnityAction reaparecerAlConfirmar;

    private void Awake()
    {
        controlesActivosAntes = new bool[controlesJugador.Length];
        panelPausa.SetActive(false);
    }

    private void Update()
    {
        foreach (Behaviour control in controlesJugador)
            if (control is PlayerController jugador && jugador.Muerto)
                return;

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

    public void MostrarMenuMuerte(UnityAction accionReaparecer)
    {
        modoMuerte = true;
        enPausa = true;
        reaparecerAlConfirmar = accionReaparecer;
        foreach (TMP_Text texto in panelPausa.GetComponentsInChildren<TMP_Text>(true))
        {
            if (texto.text == "Pausa")
                texto.text = "Has muerto";
            else if (texto.text == "Continuar")
                texto.text = "Reaparecer";
        }

        panelPausa.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EventSystem.current?.SetSelectedGameObject(botonContinuar);
    }

    public void Continuar()
    {
        if (!enPausa)
            return;

        if (modoMuerte)
        {
            modoMuerte = false;
            enPausa = false;
            panelPausa.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
            reaparecerAlConfirmar?.Invoke();
            reaparecerAlConfirmar = null;
            return;
        }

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
        if (modoMuerte)
        {
            modoMuerte = false;
            enPausa = false;
            reaparecerAlConfirmar = null;
            panelPausa.SetActive(false);
            SceneManager.LoadScene(MenuPrincipal.EscenaInicio);
            return;
        }

        Continuar();
        SceneManager.LoadScene(MenuPrincipal.EscenaInicio);
    }

    private void OnDisable()
    {
        if (!modoMuerte)
            Continuar();
    }
}
