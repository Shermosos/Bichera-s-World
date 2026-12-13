using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(CapsuleCollider), typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    public float velocidad = 5f;
    public float velocidadAcelerada = 10f;
    [SerializeField, Min(0f)] private float velocidadZombiControlado = 2.5f;

    private const float DuracionControlZombi = 20f;
    public Transform ZombiControlado { get; private set; }
    public bool EsCiudadanoControlado { get; private set; }
    public int SegundosControlRestantes => Mathf.CeilToInt(tiempoControlRestante);
    private float tiempoControlRestante;
    private AudioSource latidoPosesion;
    private Animator animadorZombiControlado;
    internal Animator AnimadorCiudadano => EsCiudadanoControlado ? animadorZombiControlado : null;
    private bool ciudadanoCorriendo;
    private bool movimientoRaizZombi;
    public bool DentroVehiculo { get; private set; }
    private readonly List<SkinnedMeshRenderer> mallasOcultasDuranteControl = new();
    private float velocidadVerticalCiudadano;
    private Vector3 ultimaPosicionSeguraCiudadano;
    private bool tienePosicionSeguraCiudadano;

    [Header("Agacharse")]
    public float alturaAgachado = 1f;

    [Header("Resistencia")]
    public float resistenciaMaxima = 100f;
    public float resistencia = 100f;
    public float consumoResistencia = 20f;
    public float recuperacionResistencia = 15f;

    [Header("Interfaz")]
    public Slider barraResistencia;
    public Image rellenoBarra;

    [Header("Vida")]
    [SerializeField, Min(1f)] private float vidaMaxima = 100f;
    [SerializeField, Min(0.1f)] private float intervaloGolpes = 1f;
    [SerializeField, Min(0f)] private float demoraRegeneracion = 2f;
    [SerializeField, Min(0f)] private float regeneracionPorSegundo = 5f;
    [SerializeField] private Color colorVida = new Color(0.9f, 0.12f, 0.12f, 1f);
    [SerializeField] private AudioClip sonidoDolor;
    [SerializeField] private AudioClip sonidoMuerte;
    private float vida;
    private float tiempoDesdeGolpe;
    private float siguienteGolpe;
    private float destelloRestante;
    private Slider barraVida;
    private Image rellenoVida;
    private Image filtroRojo;
    private AudioSource voz;
    private AudioSource pasosCarrera;
    private bool reproduciendoPasosCarrera;
    private bool muerto;
    public bool Muerto => muerto;

    [Header("Animación")]
    [SerializeField] private Animator animador;

    private static readonly int Reposo = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Caminar = Animator.StringToHash("Base Layer.Walking Left Turn");
    private static readonly int Correr = Animator.StringToHash("Base Layer.Fast Run");
    internal bool Corriendo => EsCiudadanoControlado ? ciudadanoCorriendo : estadoAnimacion == Correr;

    private CapsuleCollider capsula;
    private Rigidbody cuerpoFisico;
    private GrapplingHook gancho;
    private float giroPendiente;
    private float alturaOriginal;
    private Vector3 centroOriginal;
    private bool agotado = false;
    private int estadoAnimacion;

    void Awake()
    {
        capsula = GetComponent<CapsuleCollider>();
        cuerpoFisico = GetComponent<Rigidbody>();
        // Los prefabs antiguos creaban el cuerpo al iniciar el script de salto.
        if (cuerpoFisico == null)
            cuerpoFisico = gameObject.AddComponent<Rigidbody>();
        cuerpoFisico.constraints |= RigidbodyConstraints.FreezeRotation;
        cuerpoFisico.interpolation = RigidbodyInterpolation.Interpolate;
        gancho = GetComponent<GrapplingHook>();
    }

    void Start()
    {
        latidoPosesion = gameObject.AddComponent<AudioSource>();
        latidoPosesion.playOnAwake = false;
        latidoPosesion.clip = Resources.Load<AudioClip>("Audio/Latido");
        latidoPosesion.volume = 0.3f;
        vida = vidaMaxima;
        AudioClip clipCarrera = Resources.Load<AudioClip>("Audio/Pasos/Falls Echoing");
        if (clipCarrera != null)
        {
            pasosCarrera = gameObject.AddComponent<AudioSource>();
            pasosCarrera.clip = clipCarrera;
            pasosCarrera.playOnAwake = false;
            pasosCarrera.loop = true;
            pasosCarrera.spatialBlend = 0f;
            pasosCarrera.volume = 0.55f;
        }
        if (sonidoDolor == null)
            sonidoDolor = Resources.Load<AudioClip>("Ouch-1");
        if (sonidoMuerte == null)
            sonidoMuerte = GetComponent<GestorEnemigos>()?.SonidoMuerteZombi;
        if (sonidoDolor != null || sonidoMuerte != null)
        {
            voz = gameObject.AddComponent<AudioSource>();
            voz.playOnAwake = false;
            voz.spatialBlend = 0f;
            voz.volume = 1f;
        }

        alturaOriginal = capsula.height;
        centroOriginal = capsula.center;

        resistencia = Mathf.Clamp(
            resistencia, 0f, resistenciaMaxima
        );

        if (barraResistencia != null)
        {
            barraResistencia.minValue = 0f;
            barraResistencia.maxValue = resistenciaMaxima;
            barraResistencia.value = resistencia;
        }

        ActualizarBarra();
        CrearInterfazVida();
    }

    void Update()
    {
        if (muerto)
            return;

        ActualizarControlZombi();
        ActualizarRegeneracion();
        ActualizarEfectoDanio();
        Keyboard teclado = Keyboard.current;
        if (teclado == null)
        {
            movimientoPendiente = Vector3.zero;
            movimientoCiudadanoPendiente = Vector3.zero;
            ciudadanoCorriendo = false;
            ActualizarPasosCarrera(false);
            ActualizarAnimacion(Reposo);
            return;
        }

        // Leer movimiento WASD
        float x = 0f;
        float z = 0f;

        if (teclado.wKey.isPressed) z++;
        if (teclado.sKey.isPressed) z--;
        if (teclado.aKey.isPressed) x--;
        if (teclado.dKey.isPressed) x++;

        Vector3 movimiento =
            new Vector3(x, 0f, z).normalized;

        if (teclado.rKey.wasPressedThisFrame)
            ControlarZombi(null);

        if (ZombiControlado != null)
        {
            MoverZombi(movimiento);
            movimiento = Vector3.zero;
        }

        // Solo correr si te estás moviendo
        bool enMovimiento = movimiento.sqrMagnitude > 0f;
        bool quiereCorrer = enMovimiento &&
            (teclado.leftShiftKey.isPressed || teclado.rightShiftKey.isPressed);

        // Consumir o recuperar resistencia
        if (quiereCorrer && !agotado)
        {
            resistencia -=
                consumoResistencia * Time.deltaTime;
        }
        else
        {
            resistencia +=
                recuperacionResistencia * Time.deltaTime;
        }

        resistencia = Mathf.Clamp(
            resistencia, 0f, resistenciaMaxima
        );

        // Bloquear carrera al agotarse
        if (resistencia <= 0f)
            agotado = true;

        // Volver a permitir correr con 25 de resistencia
        if (agotado && resistencia >= 25f)
            agotado = false;

        bool corriendo = quiereCorrer && !agotado;

        ActualizarAnimacion(corriendo ? Correr : enMovimiento ? Caminar : Reposo);
        ActualizarPasosCarrera((corriendo || ciudadanoCorriendo) && !DentroVehiculo);

        float velocidadActual = corriendo
            ? velocidadAcelerada
            : velocidad;

        movimientoPendiente = movimiento * velocidadActual;

        float altura = teclado.leftCtrlKey.isPressed
            ? Mathf.Clamp(alturaAgachado, capsula.radius * 2f, alturaOriginal)
            : alturaOriginal;
        if (!Mathf.Approximately(capsula.height, altura))
        {
            capsula.height = altura;
            capsula.center = centroOriginal - Vector3.up * ((alturaOriginal - altura) * 0.5f);
        }

        // Actualizar interfaz cada fotograma
        ActualizarBarra();
    }

    private void OnDisable()
    {
        ActualizarPasosCarrera(false);
        latidoPosesion?.Stop();
    }

    private void ActualizarPasosCarrera(bool corriendo)
    {
        if (pasosCarrera == null || reproduciendoPasosCarrera == corriendo)
            return;

        reproduciendoPasosCarrera = corriendo;
        if (corriendo)
            pasosCarrera.Play();
        else
            pasosCarrera.Stop();
    }

    private Vector3 movimientoPendiente;

    internal void SolicitarGiro(float grados) => giroPendiente += grados;

    private void FixedUpdate()
    {
        if (muerto)
            return;

        if (EsCiudadanoControlado && ZombiControlado != null)
        {
            ActualizarSueloCiudadano(saltoCiudadanoPendiente);
            saltoCiudadanoPendiente = false;
        }

        if (ZombiControlado != null || cuerpoFisico.isKinematic)
        {
            giroPendiente = 0f;
            return;
        }

        Quaternion orientacion = cuerpoFisico.rotation;
        if (giroPendiente != 0f)
        {
            orientacion = Quaternion.AngleAxis(giroPendiente, Vector3.up) * orientacion;
            cuerpoFisico.MoveRotation(orientacion);
            giroPendiente = 0f;
        }

        if (gancho != null && gancho.Enganchado)
            return;

        Vector3 velocidadActual = cuerpoFisico.linearVelocity;
        Bounds limites = capsula.bounds;
        Vector3 pies = new Vector3(limites.center.x, limites.min.y, limites.center.z);
        float radio = Mathf.Min(limites.extents.x, limites.extents.z);
        float radioApoyo = radio * 0.85f;
        bool apoyado = Physics.SphereCast(pies + Vector3.up * (radioApoyo + 0.08f),
            radioApoyo, Vector3.down, out RaycastHit suelo, 0.22f, ~0,
            QueryTriggerInteraction.Ignore) && suelo.normal.y > 0.5f;
        if (!apoyado || velocidadActual.y > 2f)
            return;

        Vector3 avance = orientacion * movimientoPendiente;
        float vertical = velocidadActual.y;
        if (avance.sqrMagnitude > 0f)
        {
            const float alturaMaxima = 0.35f;
            Vector3 direccion = avance.normalized;
            float alcance = radio + avance.magnitude * Time.fixedDeltaTime;
            if (Physics.Raycast(pies + Vector3.up * 0.025f, direccion, out RaycastHit frente,
                alcance, ~0, QueryTriggerInteraction.Ignore) && frente.normal.y < 0.5f)
            {
                Vector3 encima = frente.point + direccion * 0.05f;
                encima.y = pies.y + alturaMaxima + 0.02f;
                if (Physics.Raycast(encima, Vector3.down, out RaycastHit cima, alturaMaxima + 0.02f,
                    ~0, QueryTriggerInteraction.Ignore) && cima.normal.y > 0.7f)
                {
                    float desnivel = cima.point.y - pies.y;
                    if (desnivel > 0.01f && desnivel <= alturaMaxima &&
                        !cuerpoFisico.SweepTest(Vector3.up, out _, desnivel, QueryTriggerInteraction.Ignore))
                        vertical = Mathf.Max(vertical, Mathf.Min(1.8f, desnivel / Time.fixedDeltaTime));
                }
            }
        }
        cuerpoFisico.linearVelocity = new Vector3(avance.x, vertical, avance.z);
    }

    public void ControlarZombi(Transform zombi)
    {
        ControlarObjetivo(zombi, false);
    }

    public void ControlarCiudadano(PeatonCivil ciudadano)
    {
        ControlarObjetivo(ciudadano != null ? ciudadano.transform : null, ciudadano != null);
    }

    private void ControlarObjetivo(Transform objetivo, bool esCiudadano)
    {
        PeatonCivil civilAnterior = ZombiControlado != null
            ? ZombiControlado.GetComponent<PeatonCivil>() : null;
        if (civilAnterior != null)
            civilAnterior.EstablecerControlJugador(false);

        if (animadorZombiControlado != null)
            animadorZombiControlado.applyRootMotion = movimientoRaizZombi;

        giroPendiente = 0f;
        movimientoCiudadanoPendiente = Vector3.zero;
        saltoCiudadanoPendiente = false;
        ZombiControlado = objetivo;
        EsCiudadanoControlado = objetivo != null && esCiudadano;
        ciudadanoCorriendo = false;
        animadorZombiControlado = objetivo != null ? objetivo.GetComponentInChildren<Animator>() : null;
        if (animadorZombiControlado != null)
        {
            movimientoRaizZombi = animadorZombiControlado.applyRootMotion;
            animadorZombiControlado.applyRootMotion = false;
        }

        if (EsCiudadanoControlado)
        {
            objetivo.GetComponent<PeatonCivil>()?.EstablecerControlJugador(true);
            velocidadVerticalCiudadano = 0f;
            ultimaPosicionSeguraCiudadano = objetivo.position;
            tienePosicionSeguraCiudadano = true;
        }
        else
            tienePosicionSeguraCiudadano = false;

        latidoPosesion?.Stop();
        tiempoControlRestante = objetivo != null && !EsCiudadanoControlado ? DuracionControlZombi : 0f;
        ActualizarVisibilidadPersonaje(objetivo != null || DentroVehiculo);
    }

    public void RecibirGolpeZombi()
    {
        if (muerto || vida <= 0f || Time.time < siguienteGolpe)
            return;

        siguienteGolpe = Time.time + intervaloGolpes;
        destelloRestante = 0.3f;
        tiempoDesdeGolpe = 0f;
        if (voz != null && sonidoDolor != null)
            voz.PlayOneShot(sonidoDolor, 1.4f);
        vida = Mathf.Max(0f, vida - Random.Range(20, 36));
        if (barraVida != null)
            barraVida.value = vida;
        ActualizarColorVida();

        if (vida <= 0f)
            MostrarPantallaMuerte();
    }

    private void MostrarPantallaMuerte()
    {
        muerto = true;
        ActualizarPasosCarrera(false);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (voz != null && sonidoMuerte != null)
        {
            voz.Stop();
            voz.ignoreListenerPause = true;
            voz.PlayOneShot(sonidoMuerte, 1.25f);
            StartCoroutine(DetenerGritoMuerte());
        }

        MenuPausa menuPausa = FindAnyObjectByType<MenuPausa>();
        if (menuPausa != null)
            menuPausa.MostrarMenuMuerte(Reaparecer);
        else
            CrearPantallaMuerte();
    }

    private IEnumerator DetenerGritoMuerte()
    {
        yield return new WaitForSecondsRealtime(Mathf.Min(1f, sonidoMuerte.length));
        if (voz != null)
            voz.Stop();
    }

    private void Reaparecer()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void IrAlMenuPrincipal()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(MenuPrincipal.EscenaInicio);
    }

    private void CrearPantallaMuerte()
    {
        if (barraResistencia == null)
            return;

        Transform canvas = barraResistencia.transform.parent;
        TMP_Text plantilla = FindAnyObjectByType<TextMeshProUGUI>();
        GameObject fondo = new GameObject("Pantalla de muerte", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform fondoRect = fondo.GetComponent<RectTransform>();
        fondoRect.SetParent(canvas, false);
        fondoRect.anchorMin = Vector2.zero;
        fondoRect.anchorMax = Vector2.one;
        fondoRect.offsetMin = Vector2.zero;
        fondoRect.offsetMax = Vector2.zero;
        Image fondoImagen = fondo.GetComponent<Image>();
        fondoImagen.color = new Color(0.015f, 0.02f, 0.025f, 0.88f);
        fondoImagen.raycastTarget = true;
        fondoRect.SetAsLastSibling();

        GameObject panel = new GameObject("Panel de muerte", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.SetParent(fondoRect, false);
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(440f, 220f);
        panel.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.11f, 0.98f);

        if (plantilla != null)
            CrearTextoPanel(plantilla, panelRect, "Título muerte", "Has muerto", new Vector2(0f, 58f), new Vector2(400f, 54f), 32f);

        Button reaparecer = CrearBotonMuerte(panelRect, plantilla, "Reaparecer", new Vector2(0f, -24f));
        Button menu = CrearBotonMuerte(panelRect, plantilla, "Menú principal", new Vector2(0f, -90f));
        reaparecer.onClick.AddListener(Reaparecer);
        menu.onClick.AddListener(IrAlMenuPrincipal);
        EventSystem.current?.SetSelectedGameObject(reaparecer.gameObject);
    }

    private Button CrearBotonMuerte(RectTransform padre, TMP_Text plantilla, string texto, Vector2 posicion)
    {
        GameObject objeto = new GameObject("Botón " + texto, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform rect = objeto.GetComponent<RectTransform>();
        rect.SetParent(padre, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicion;
        rect.sizeDelta = new Vector2(300f, 52f);

        Image imagen = objeto.GetComponent<Image>();
        imagen.color = new Color(0.16f, 0.34f, 0.39f, 1f);
        Button boton = objeto.GetComponent<Button>();
        boton.targetGraphic = imagen;
        boton.transition = Selectable.Transition.ColorTint;
        if (plantilla != null)
            CrearTextoPanel(plantilla, rect, "Texto " + texto, texto, Vector2.zero, new Vector2(280f, 44f), 20f);
        return boton;
    }

    private void CrearTextoPanel(TMP_Text plantilla, RectTransform padre, string nombre, string texto,
        Vector2 posicion, Vector2 tamano, float fuente)
    {
        GameObject objeto = Instantiate(plantilla.gameObject, padre, false);
        objeto.name = nombre;
        TMP_Text etiqueta = objeto.GetComponent<TMP_Text>();
        etiqueta.text = texto;
        etiqueta.fontSize = fuente;
        etiqueta.color = Color.white;
        etiqueta.alignment = TextAlignmentOptions.Center;
        etiqueta.raycastTarget = false;
        RectTransform rect = objeto.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = posicion;
        rect.sizeDelta = tamano;
    }

    public void RestaurarVidaCompleta()
    {
        vida = vidaMaxima;
        tiempoDesdeGolpe = 0f;
        if (barraVida != null)
            barraVida.value = vida;
        ActualizarColorVida();
    }

    private void CrearInterfazVida()
    {
        if (barraResistencia == null)
            return;

        RectTransform resistenciaRect = barraResistencia.GetComponent<RectTransform>();
        Transform padre = resistenciaRect.parent;
        GameObject copia = Instantiate(barraResistencia.gameObject, padre, false);
        copia.name = "Barra de vida";
        RectTransform vidaRect = copia.GetComponent<RectTransform>();
        vidaRect.anchorMin = vidaRect.anchorMax = new Vector2(0f, 0f);
        vidaRect.pivot = new Vector2(0f, 0f);
        vidaRect.anchoredPosition = new Vector2(24f, 40f);
        resistenciaRect.anchoredPosition = new Vector2(24f, 24f);

        barraVida = copia.GetComponent<Slider>();
        barraVida.minValue = 0;
        barraVida.maxValue = vidaMaxima;
        barraVida.value = vida;
        if (barraVida.fillRect != null)
            rellenoVida = barraVida.fillRect.GetComponent<Image>();
        ActualizarColorVida();

        TMP_Text plantilla = FindFirstObjectByType<TextMeshProUGUI>();
        if (plantilla != null)
        {
            CrearEtiqueta(plantilla, padre, "Vida", 38f);
            CrearEtiqueta(plantilla, padre, "Stamina", 22f);
        }

        var overlayObject = new GameObject("Destello de daño", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
        overlayRect.SetParent(padre, false);
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        filtroRojo = overlayObject.GetComponent<Image>();
        filtroRojo.color = Color.clear;
        filtroRojo.raycastTarget = false;
        overlayRect.SetAsLastSibling();
    }

    private TMP_Text CrearEtiqueta(TMP_Text plantilla, Transform padre, string texto, float y)
    {
        GameObject objeto = Instantiate(plantilla.gameObject, padre, false);
        objeto.name = "Etiqueta " + texto;
        TMP_Text etiqueta = objeto.GetComponent<TMP_Text>();
        etiqueta.text = texto;
        etiqueta.fontSize = 14f;
        etiqueta.color = Color.white;
        etiqueta.alignment = TextAlignmentOptions.MidlineLeft;
        etiqueta.raycastTarget = false;

        RectTransform rect = objeto.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(180f, y);
        rect.sizeDelta = new Vector2(80f, 16f);
        return etiqueta;
    }

    private void ActualizarEfectoDanio()
    {
        if (filtroRojo == null)
            return;

        destelloRestante = Mathf.Max(0f, destelloRestante - Time.unscaledDeltaTime);
        float alpha = destelloRestante > 0f
            ? 0.42f * destelloRestante / 0.3f
            : 0f;
        if (vida < 20f)
            alpha = Mathf.Max(alpha, 0.18f + 0.2f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f)));

        Color color = colorVida;
        color.a = alpha;
        filtroRojo.color = color;
    }

    private void ActualizarRegeneracion()
    {
        if (vida >= 50f)
            return;

        tiempoDesdeGolpe += Time.deltaTime;
        if (tiempoDesdeGolpe < demoraRegeneracion)
            return;

        vida = Mathf.Min(50f, vida + regeneracionPorSegundo * Time.deltaTime);
        if (barraVida != null)
            barraVida.value = vida;
        ActualizarColorVida();
    }

    private void ActualizarColorVida()
    {
        if (rellenoVida == null)
            return;

        rellenoVida.color = vida > 66f
            ? new Color(0.2f, 0.8f, 0.25f, 1f)
            : vida > 33f
                ? new Color(1f, 0.55f, 0.08f, 1f)
                : Color.red;
    }

    public void CambiarOcupacionVehiculo(bool dentro)
    {
        DentroVehiculo = dentro;
        ActualizarVisibilidadPersonaje(dentro || ZombiControlado != null);
    }

    internal void MostrarBarraResistencia(bool visible)
    {
        if (barraResistencia != null)
            barraResistencia.gameObject.SetActive(visible);
    }

    private void ActualizarVisibilidadPersonaje(bool ocultar)
    {
        if (!ocultar)
        {
            foreach (SkinnedMeshRenderer malla in mallasOcultasDuranteControl)
            {
                if (malla != null)
                    malla.forceRenderingOff = false;
            }
            mallasOcultasDuranteControl.Clear();
            return;
        }

        foreach (SkinnedMeshRenderer malla in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (malla.forceRenderingOff)
                continue;

            malla.forceRenderingOff = true;
            mallasOcultasDuranteControl.Add(malla);
        }
    }

    private void ActualizarControlZombi()
    {
        if (EsCiudadanoControlado)
        {
            if (ZombiControlado == null)
                ControlarZombi(null);
            return;
        }

        if (tiempoControlRestante <= 0f)
            return;

        int segundoAnterior = SegundosControlRestantes;
        tiempoControlRestante -= Time.deltaTime;
        if (ZombiControlado == null || tiempoControlRestante <= 0f)
            ControlarZombi(null);
        else if (SegundosControlRestantes <= 3 && SegundosControlRestantes < segundoAnterior)
            latidoPosesion.Play();
    }

    private void MoverZombi(Vector3 movimiento)
    {
        PeatonCivil ciudadano = EsCiudadanoControlado && ZombiControlado != null
            ? ZombiControlado.GetComponent<PeatonCivil>() : null;
        bool corriendo = Keyboard.current != null &&
            (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
        bool agachado = Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed;
        bool moviendose = movimiento.sqrMagnitude > 0f;
        ciudadanoCorriendo = EsCiudadanoControlado && moviendose && corriendo;
        ciudadano?.ActualizarMovimientoControlado(moviendose, ciudadanoCorriendo, agachado);
        if (EsCiudadanoControlado)
        {
            movimientoCiudadanoPendiente = Vector3.zero;
            saltoCiudadanoPendiente |= Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        }
        if (!moviendose)
            return;

        Vector3 direccion = ZombiControlado.TransformDirection(movimiento);
        float velocidadControl = EsCiudadanoControlado
            ? (ciudadanoCorriendo ? velocidadAcelerada : velocidad)
            : velocidadZombiControlado;
        if (EsCiudadanoControlado && ciudadano != null)
        {
            movimientoCiudadanoPendiente = movimiento * velocidadControl;
        }
        else
            ZombiControlado.position += direccion * (velocidadControl * Time.deltaTime);
    }

    private Vector3 movimientoCiudadanoPendiente;
    private bool saltoCiudadanoPendiente;

    private void ActualizarSueloCiudadano(bool solicitarSalto)
    {
        if (ZombiControlado == null)
            return;

        Rigidbody cuerpoCivil = ZombiControlado.GetComponent<Rigidbody>();
        Vector3 posicion = cuerpoCivil != null ? cuerpoCivil.position : ZombiControlado.position;
        Quaternion orientacion = cuerpoCivil != null ? cuerpoCivil.rotation : ZombiControlado.rotation;
        if (giroPendiente != 0f && cuerpoCivil != null)
        {
            orientacion = Quaternion.AngleAxis(giroPendiente, Vector3.up) * orientacion;
            cuerpoCivil.MoveRotation(orientacion);
        }
        posicion += orientacion * movimientoCiudadanoPendiente * Time.fixedDeltaTime;
        bool haySuelo = Physics.Raycast(posicion + Vector3.up * 1.5f, Vector3.down,
            out RaycastHit suelo, 4f, ~0, QueryTriggerInteraction.Ignore) && suelo.normal.y > 0.55f;
        bool apoyado = haySuelo && Mathf.Abs(posicion.y - suelo.point.y) <= 0.22f;

        if (apoyado && velocidadVerticalCiudadano <= 0f)
        {
            posicion.y = suelo.point.y;
            velocidadVerticalCiudadano = 0f;
            ultimaPosicionSeguraCiudadano = posicion;
            tienePosicionSeguraCiudadano = true;
        }

        if (apoyado && solicitarSalto)
            velocidadVerticalCiudadano = 5.5f;

        velocidadVerticalCiudadano += Physics.gravity.y * Time.fixedDeltaTime;
        posicion.y += velocidadVerticalCiudadano * Time.fixedDeltaTime;

        if (haySuelo && velocidadVerticalCiudadano <= 0f && posicion.y <= suelo.point.y + 0.12f)
        {
            posicion.y = suelo.point.y;
            velocidadVerticalCiudadano = 0f;
            ultimaPosicionSeguraCiudadano = posicion;
            tienePosicionSeguraCiudadano = true;
        }
        else if (!haySuelo && tienePosicionSeguraCiudadano &&
            posicion.y < ultimaPosicionSeguraCiudadano.y - 0.35f)
        {
            posicion = ultimaPosicionSeguraCiudadano;
            velocidadVerticalCiudadano = 0f;
        }

        if (cuerpoCivil != null)
            cuerpoCivil.MovePosition(posicion);
        else
            ZombiControlado.position = posicion;
    }

    private void ActualizarAnimacion(int estado)
    {
        if (animador == null || estadoAnimacion == estado)
            return;

        animador.CrossFadeInFixedTime(estado, 0.12f);
        estadoAnimacion = estado;
    }

    void ActualizarBarra()
    {
        float porcentaje = resistenciaMaxima > 0f
            ? resistencia / resistenciaMaxima
            : 0f;

        if (barraResistencia != null)
        {
            barraResistencia.maxValue = resistenciaMaxima;
            barraResistencia.value = resistencia;
        }

        if (rellenoBarra != null)
        {
            if (porcentaje > 0.75f)
                rellenoBarra.color = Color.green;
            else if (porcentaje > 0.50f)
                rellenoBarra.color = Color.yellow;
            else if (porcentaje > 0.25)
                rellenoBarra.color = Color.orange;
            else
            {
                rellenoBarra.color = Color.red;
            }
            
        }
    }
}
