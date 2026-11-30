using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class MenuPrincipal : MonoBehaviour
{
    public const string EscenaInicio = "PantallaPrincipal";
    private const string EscenaJuego = "Escena Principal";
    private static bool abrirCreditosAlCargar;

    public GameObject panelAjustes;
    public GameObject panelCreditos;
    public GameObject botonJugar;
    public GameObject botonAjustes;
    public GameObject botonCreditos;
    [SerializeField] private GameObject volverAjustes;
    [SerializeField] private GameObject volverCreditos;
    [SerializeField] private GameObject pantallaCarga;
    private bool cargando;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEstadoDeInicio()
    {
        abrirCreditosAlCargar = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void IniciarDesdeElMenu()
    {
        if (SceneManager.GetActiveScene().name == EscenaJuego)
            SceneManager.LoadScene(EscenaInicio);
    }

    public static void MostrarCreditosDeVictoria()
    {
        abrirCreditosAlCargar = true;
        SceneManager.LoadScene(EscenaInicio);
    }

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (abrirCreditosAlCargar)
        {
            abrirCreditosAlCargar = false;
            AbrirCreditos();
        }
        else
        {
            MostrarPanel(null, botonJugar);
        }
    }

    private void Update()
    {
        if (cargando || Keyboard.current?.escapeKey.wasPressedThisFrame != true)
            return;

        if (panelAjustes.activeSelf)
            CerrarAjustes();
        else if (panelCreditos.activeSelf)
            CerrarCreditos();
    }

    public void Jugar()
    {
        if (cargando)
            return;

        cargando = true;
        StartCoroutine(CargarPartida());
    }

    private IEnumerator CargarPartida()
    {
        MostrarPanel(null, null);
        pantallaCarga.SetActive(true);

        yield return null;
        yield return SceneManager.LoadSceneAsync(EscenaJuego);
    }

    public void AbrirAjustes()
    {
        MostrarPanel(panelAjustes, volverAjustes);
    }

    public void CerrarAjustes()
    {
        MostrarPanel(null, botonAjustes);
    }

    public void AbrirCreditos()
    {
        MostrarPanel(panelCreditos, volverCreditos);
    }

    public void CerrarCreditos()
    {
        MostrarPanel(null, botonCreditos);
    }

    private void MostrarPanel(GameObject panel, GameObject foco)
    {
        panelAjustes.SetActive(panel == panelAjustes);
        panelCreditos.SetActive(panel == panelCreditos);
        bool mostrarInicio = panel == null && !cargando;
        botonJugar.SetActive(mostrarInicio);
        botonAjustes.SetActive(mostrarInicio);
        botonCreditos.SetActive(mostrarInicio);
        EventSystem.current?.SetSelectedGameObject(foco);
    }
}
