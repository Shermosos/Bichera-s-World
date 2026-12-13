using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public class CarController : MonoBehaviour
{
    [Header("Wheel Colliders")]
    public WheelCollider frontLeft;
    public WheelCollider frontRight;
    public WheelCollider rearLeft;
    public WheelCollider rearRight;

    [Header("Wheel Models")]
    public Transform frontLeftModel;
    public Transform frontRightModel;
    public Transform rearLeftModel;
    public Transform rearRightModel;

    [Header("Input System")]
    public InputActionReference moveAction;
    public InputActionReference handbrakeAction;

    [Header("Car Settings")]
    public float motorForce = 2000f;
    public float brakeForce = 4000f;
    public float maxSteerAngle = 30f;
    [SerializeField, Min(1f)] private float velocidadMaxima = 18f;
    [SerializeField] private bool ajustarAlSueloAlIniciar;
    [SerializeField, Min(0f)] private float alturaBordillo = 0.45f;

    [Header("Audio")]
    [SerializeField] private AudioClip sonidoMotor;
    [SerializeField] private AudioClip sonidoPinchazo;
    [SerializeField] private AudioClip sonidoGolpeFuerte;

    [Header("Daños visuales")]
    [SerializeField, Min(0.5f)] private float velocidadMinimaAbolladura = 3.5f;
    [SerializeField, Range(0.2f, 1.5f)] private float radioAbolladura = 0.72f;
    [SerializeField, Range(0.02f, 0.35f)] private float fuerzaAbolladura = 0.16f;
    [SerializeField, Range(0.05f, 0.7f)] private float deformacionMaxima = 0.42f;

    [Header("Center Of Mass")]
    public Transform centerOfMass;

    private Rigidbody rb;
    public float VelocidadKmh => Vector3.ProjectOnPlane(rb.linearVelocity, Vector3.up).magnitude * 3.6f;
    private BoxCollider chasis;
    private AudioSource audioMotor;
    private AudioSource audioGolpe;
    private GestorEnemigos gestorEnemigos;

    private float acceleration;
    private float steering;
    private bool handbrake;
    private bool ocupado;
    private float avanceAntesDelContacto;
    private Transform conductoraIA;
    private PlayerController objetivoIA;
    private float marchaAtrasHasta;
    private float giroMarchaAtras;
    private bool atropelloIA;
    private float siguienteDecisionIA;
    private float reducirPorBordilloHasta;
    private const float DeceleracionIA = 5f;
    private static readonly float[] GirosIA = { 0f, -0.33f, 0.33f, -0.67f, 0.67f, -1f, 1f };
    private static readonly HashSet<Collider> zonasImpactoNeumaticos = new();
    private readonly WheelCollider[] ruedas = new WheelCollider[4];
    private readonly Transform[] modelosRueda = new Transform[4];
    private readonly SphereCollider[] zonasNeumatico = new SphereCollider[4];
    private readonly List<Vector3> caminoIA = new();
    private readonly List<Vector3> caminoNuevoIA = new();
    private Coroutine calculoRutaIA;
    private int puntoRutaIA;
    private float consultarRutaDesde;
    private float comprobarProgresoDesde;
    private Vector3 ultimaPosicionIA;
    private bool forzarReplanIA;
    private Vector3 destinoPlanificadoIA;
    private Vector3 ultimaPosicionObjetivoIA;
    private Vector3 velocidadObjetivoIA;
    private float ultimaMuestraObjetivoIA;
    private Vector3 bloqueoIA;
    private float recordarBloqueoHasta;
    private readonly RaycastHit[] obstaculosIA = new RaycastHit[24];
    private readonly Collider[] contactosFrontales = new Collider[24];
    private readonly List<MallaDeformable> carroceriaDeformable = new();
    private float siguienteAbolladura;
    private float siguienteSonidoGolpe;

    private sealed class MallaDeformable
    {
        public Mesh malla;
        public Transform transformacion;
        public Vector3[] originales;
        public Vector3[] vertices;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.maxDepenetrationVelocity = 2f;
        chasis = GetComponent<BoxCollider>();
        PrepararCarroceriaDeformable();
        if (ajustarAlSueloAlIniciar)
            AjustarAlSuelo();

        if (centerOfMass != null)
        {
            rb.centerOfMass =
                transform.InverseTransformPoint(centerOfMass.position);
        }
        else
        {
            rb.centerOfMass = new Vector3(0f, 0.45f, 0f);
        }

        if (frontLeftModel == null)
            frontLeftModel = transform.Find("Wheel (2)");
        if (frontRightModel == null)
            frontRightModel = transform.Find("Wheel");
        if (rearLeftModel == null)
            rearLeftModel = transform.Find("Wheel (3)");
        if (rearRightModel == null)
            rearRightModel = transform.Find("Wheel (1)");

        frontLeft = PrepararRueda(frontLeft, frontLeftModel);
        frontRight = PrepararRueda(frontRight, frontRightModel);
        rearLeft = PrepararRueda(rearLeft, rearLeftModel);
        rearRight = PrepararRueda(rearRight, rearRightModel);

        if (frontLeft == null || frontRight == null || rearLeft == null || rearRight == null)
        {
            Debug.LogError("La Pickup necesita los cuatro modelos de rueda para configurar la suspensión.", this);
            enabled = false;
            return;
        }

        ruedas[0] = frontLeft;
        ruedas[1] = frontRight;
        ruedas[2] = rearLeft;
        ruedas[3] = rearRight;
        modelosRueda[0] = frontLeftModel;
        modelosRueda[1] = frontRightModel;
        modelosRueda[2] = rearLeftModel;
        modelosRueda[3] = rearRightModel;
        for (int i = 0; i < ruedas.Length; i++)
            CrearZonaImpactoNeumatico(i);

        if (sonidoMotor != null)
        {
            audioMotor = gameObject.AddComponent<AudioSource>();
            audioMotor.playOnAwake = false;
            audioMotor.loop = true;
            audioMotor.clip = sonidoMotor;
            audioMotor.volume = 0.35f;
            audioMotor.spatialBlend = 1f;
            audioMotor.minDistance = 9f;
            audioMotor.maxDistance = 30f;
            audioMotor.dopplerLevel = 0f;
        }

        if (sonidoGolpeFuerte != null)
        {
            audioGolpe = gameObject.AddComponent<AudioSource>();
            audioGolpe.playOnAwake = false;
            audioGolpe.spatialBlend = 0.35f;
            audioGolpe.rolloffMode = AudioRolloffMode.Linear;
            audioGolpe.minDistance = 12f;
            audioGolpe.maxDistance = 70f;
            audioGolpe.dopplerLevel = 0f;
            audioGolpe.priority = 32;
            audioGolpe.volume = 1f;
        }
    }

    private void AjustarAlSuelo()
    {
        Vector3 origen = transform.position + Vector3.up * 15f;
        if (ProyectilEnergia.BuscarImpacto(origen, Vector3.down, 60f, transform, null, out RaycastHit suelo))
            rb.position = suelo.point + Vector3.up * 0.18f;
    }

    private WheelCollider PrepararRueda(WheelCollider rueda, Transform modelo)
    {
        if (rueda != null || modelo == null)
            return rueda;

        GameObject soporte = new GameObject("Suspensión " + modelo.name);
        soporte.transform.SetParent(transform, false);
        soporte.transform.localPosition = modelo.localPosition + Vector3.up * 0.12f;
        rueda = soporte.AddComponent<WheelCollider>();
        rueda.radius = 0.38f;
        rueda.mass = 28f;
        rueda.suspensionDistance = 0.24f;
        rueda.forceAppPointDistance = 0.15f;
        JointSpring suspension = rueda.suspensionSpring;
        suspension.spring = 26000f;
        suspension.damper = 4200f;
        rueda.suspensionSpring = suspension;
        return rueda;
    }

    private void CrearZonaImpactoNeumatico(int indice)
    {
        Transform modelo = modelosRueda[indice];
        if (modelo == null || ruedas[indice] == null)
            return;

        var zona = new GameObject("Zona impacto neumático");
        zona.layer = modelo.gameObject.layer;
        zona.transform.SetParent(modelo, false);
        SphereCollider collider = zona.AddComponent<SphereCollider>();
        collider.isTrigger = true;
        collider.radius = ruedas[indice].radius * 0.92f;
        zonasNeumatico[indice] = collider;
        zonasImpactoNeumaticos.Add(collider);
    }

    internal static bool EsZonaImpactoNeumatico(Collider collider) =>
        collider != null && zonasImpactoNeumaticos.Contains(collider);

    internal bool DispararNeumatico(Collider collider, Vector3 puntoImpacto)
    {
        for (int i = 0; i < zonasNeumatico.Length; i++)
        {
            if (zonasNeumatico[i] != collider || !ruedas[i].enabled)
                continue;

            zonasImpactoNeumaticos.Remove(zonasNeumatico[i]);
            zonasNeumatico[i].enabled = false;
            ruedas[i].enabled = false;
            if (modelosRueda[i] != null)
                modelosRueda[i].gameObject.SetActive(false);
            if (sonidoPinchazo != null)
                AudioSource.PlayClipAtPoint(sonidoPinchazo, puntoImpacto, 1f);
            return true;
        }

        return false;
    }

    public void CambiarOcupacion(bool tieneConductor, GestorEnemigos enemigos = null)
    {
        ocupado = tieneConductor;
        LimpiarRutaIA();
        conductoraIA = null;
        objetivoIA = null;
        marchaAtrasHasta = 0f;
        siguienteDecisionIA = 0f;
        reducirPorBordilloHasta = 0f;
        atropelloIA = false;
        gestorEnemigos = tieneConductor ? enemigos : null;
        acceleration = 0f;
        steering = 0f;
        handbrake = false;

        if (audioMotor == null)
            return;

        if (ocupado)
            audioMotor.Play();
        else
            audioMotor.Stop();
    }

    internal void ConducirContra(Transform conductora, PlayerController objetivo)
    {
        CambiarOcupacion(true);
        conductoraIA = conductora;
        objetivoIA = objetivo;
        ultimaPosicionIA = transform.position;
        comprobarProgresoDesde = Time.time + 2.5f;
        ultimaPosicionObjetivoIA = objetivo.transform.position;
        ultimaMuestraObjetivoIA = Time.time;
        forzarReplanIA = true;
    }

    private void LimpiarRutaIA()
    {
        if (calculoRutaIA != null)
            StopCoroutine(calculoRutaIA);
        calculoRutaIA = null;
        caminoIA.Clear();
        caminoNuevoIA.Clear();
        puntoRutaIA = 0;
        consultarRutaDesde = 0f;
        recordarBloqueoHasta = 0f;
        forzarReplanIA = false;
        velocidadObjetivoIA = Vector3.zero;
    }

    private Vector3 ElegirDestinoIA(Vector3 frente, float velocidad)
    {
        Vector3 objetivo = objetivoIA.transform.position;
        float distancia = Vector3.ProjectOnPlane(objetivo - transform.position, Vector3.up).magnitude;
        float intervalo = Time.time - ultimaMuestraObjetivoIA;
        if (intervalo >= 0.08f)
        {
            Vector3 cambio = Vector3.ProjectOnPlane(objetivo - ultimaPosicionObjetivoIA, Vector3.up);
            velocidadObjetivoIA = Vector3.Lerp(velocidadObjetivoIA,
                Vector3.ClampMagnitude(cambio / intervalo, 22f), 0.35f);
            ultimaMuestraObjetivoIA = Time.time;
            ultimaPosicionObjetivoIA = objetivo;
        }

        // Adelanta la intercepción en rectas sin sobrepasar al jugador de cerca.
        Vector3 previsto = objetivo + Vector3.ClampMagnitude(
            velocidadObjetivoIA * Mathf.Clamp((distancia - 6f) / 22f, 0f, 1.3f), 14f);
        if (Time.time >= comprobarProgresoDesde)
        {
            float avanceFisico = Vector3.ProjectOnPlane(
                transform.position - ultimaPosicionIA, Vector3.up).magnitude;
            bool atascada = distancia > 8f && avanceFisico < 2f;
            if (atascada)
            {
                Vector3 haciaObjetivo = Vector3.ProjectOnPlane(objetivo - transform.position, Vector3.up).normalized;
                bloqueoIA = transform.position + (haciaObjetivo.sqrMagnitude > 0.01f ? haciaObjetivo : frente) * 5f;
                recordarBloqueoHasta = Time.time + 7f;
                consultarRutaDesde = 0f;
                forzarReplanIA = true;
            }
            ultimaPosicionIA = transform.position;
            comprobarProgresoDesde = Time.time + 2.5f;
        }

        RutaCamioneta mapa = RutaCamioneta.Actual();
        if (Time.time >= consultarRutaDesde && calculoRutaIA == null)
        {
            bool recuerdaBloqueo = Time.time < recordarBloqueoHasta;
            Vector3 haciaObjetivoDirecto = Vector3.ProjectOnPlane(objetivo - transform.position, Vector3.up).normalized;
            float alcanceDirecto = Mathf.Min(distancia, 16f);
            bool viaDirecta = distancia <= 34f && !recuerdaBloqueo &&
                Vector3.Angle(frente, haciaObjetivoDirecto) <= 38f &&
                mapa.TramoLibre(transform.position, objetivo) &&
                DistanciaLibreIA(frente, 0f, 1f, alcanceDirecto, velocidad, out _) >= alcanceDirecto - 1f;
            if (viaDirecta)
            {
                if (calculoRutaIA != null)
                {
                    StopCoroutine(calculoRutaIA);
                    calculoRutaIA = null;
                }
                caminoIA.Clear();
                caminoNuevoIA.Clear();
                puntoRutaIA = 0;
                forzarReplanIA = false;
                consultarRutaDesde = Time.time + 0.7f;
            }
            else if (puntoRutaIA >= caminoIA.Count || forzarReplanIA ||
                (previsto - destinoPlanificadoIA).sqrMagnitude >= 100f)
            {
                destinoPlanificadoIA = previsto;
                calculoRutaIA = StartCoroutine(CalcularRutaIA(mapa, previsto, recuerdaBloqueo ? bloqueoIA : null));
                consultarRutaDesde = Time.time + 1.4f;
                forzarReplanIA = false;
            }
            else
                consultarRutaDesde = Time.time + 0.7f;
        }

        while (puntoRutaIA < caminoIA.Count)
        {
            float distanciaPunto = Vector3.ProjectOnPlane(
                caminoIA[puntoRutaIA] - transform.position, Vector3.up).sqrMagnitude;
            if (distanciaPunto >= 16f)
                break;
            if (distanciaPunto > 2.25f && puntoRutaIA + 1 < caminoIA.Count &&
                !mapa.TramoLibre(transform.position, caminoIA[puntoRutaIA + 1]))
                break;
            puntoRutaIA++;
        }

        if (puntoRutaIA >= caminoIA.Count)
            return distancia < 18f ? objetivo : previsto;

        // Solo se cortan esquinas si la carrocería cabe por todo el segmento.
        float alcance = Mathf.Lerp(7f, 18f, Mathf.Abs(velocidad) / 12f);
        int elegido = puntoRutaIA;
        for (int i = puntoRutaIA + 1; i < Mathf.Min(caminoIA.Count, puntoRutaIA + 5); i++)
        {
            if ((caminoIA[i] - transform.position).sqrMagnitude > alcance * alcance ||
                !mapa.TramoLibre(transform.position, caminoIA[i]))
                break;
            elegido = i;
        }
        puntoRutaIA = elegido;
        return caminoIA[puntoRutaIA];
    }

    private IEnumerator CalcularRutaIA(RutaCamioneta mapa, Vector3 destino, Vector3? bloqueo)
    {
        yield return null;
        yield return mapa.Buscar(transform.position, destino, bloqueo, caminoNuevoIA);
        caminoIA.Clear();
        caminoIA.AddRange(caminoNuevoIA);
        puntoRutaIA = 0;
        calculoRutaIA = null;
    }

    private void ActualizarConduccionIA(float velocidad)
    {
        if (Time.time < siguienteDecisionIA)
            return;

        siguienteDecisionIA = Time.time + 0.1f;
        Vector3 frente = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 destino = Vector3.ProjectOnPlane(ElegirDestinoIA(frente, velocidad) - transform.position, Vector3.up);
        float angulo = Vector3.SignedAngle(frente, destino, Vector3.up);
        if (Time.time < marchaAtrasHasta)
        {
            float espacioDetras = DistanciaLibreIA(frente, giroMarchaAtras, -1f, 5f, velocidad, out _);
            AplicarVelocidadIA(-Mathf.Min(3f, VelocidadSeguraIA(espacioDetras, velocidad)), velocidad, giroMarchaAtras);
            return;
        }

        float anticipacion = Mathf.Clamp(6f + velocidad * 0.35f +
            Mathf.Max(0f, velocidad) * Mathf.Max(0f, velocidad) / (2f * DeceleracionIA), 8f, 24f);
        Vector3 direccionObjetivo = destino.normalized;
        float mejorPuntuacion = float.NegativeInfinity;
        float mejorGiro = 0f;
        float mejorEspacio = 0f;
        foreach (float giro in GirosIA)
        {
            float libre = DistanciaLibreIA(frente, giro, 1f, anticipacion, velocidad, out Vector3 avance);
            float progreso = Vector3.Dot(avance.normalized, direccionObjetivo);
            float puntuacion = libre / anticipacion * 10f + progreso * 8f - Mathf.Abs(giro - steering) * 0.65f;
            if (puntuacion <= mejorPuntuacion)
                continue;

            mejorPuntuacion = puntuacion;
            mejorGiro = giro;
            mejorEspacio = libre;
        }

        if (velocidad < 0.7f && (mejorEspacio < 2.6f || Mathf.Abs(angulo) > 115f))
        {
            float giroPreferido = angulo >= 0f ? -1f : 1f;
            float librePreferido = DistanciaLibreIA(frente, giroPreferido, -1f, 5f, velocidad, out _);
            float libreOpuesto = DistanciaLibreIA(frente, -giroPreferido, -1f, 5f, velocidad, out _);
            if (Mathf.Max(librePreferido, libreOpuesto) > 2.2f)
            {
                giroMarchaAtras = librePreferido + 0.35f >= libreOpuesto ? giroPreferido : -giroPreferido;
                marchaAtrasHasta = Time.time + 1f;
                AplicarVelocidadIA(-2.5f, velocidad, giroMarchaAtras);
                return;
            }
        }

        float intensidadGiro = Mathf.Max(Mathf.Abs(mejorGiro), Mathf.InverseLerp(18f, 85f, Mathf.Abs(angulo)));
        float limiteGiro = Mathf.Lerp(12f, 5f, intensidadGiro);
        float distanciaBordillo = Mathf.Clamp(2.2f + Mathf.Max(velocidad, 0f) * 0.35f, 2.2f, 6f);
        Vector3 direccionBordillo = Quaternion.AngleAxis(mejorGiro * 15f, Vector3.up) * frente;
        bool bordilloDelante = DetectarBordillo(frontLeft, direccionBordillo, distanciaBordillo) > 0f ||
            DetectarBordillo(frontRight, direccionBordillo, distanciaBordillo) > 0f;
        if (bordilloDelante)
            reducirPorBordilloHasta = Time.time + 0.75f;

        if (Time.time < reducirPorBordilloHasta)
            limiteGiro = Mathf.Min(limiteGiro, 3.8f);

        AplicarVelocidadIA(Mathf.Min(limiteGiro, VelocidadSeguraIA(mejorEspacio, velocidad)), velocidad, mejorGiro);
        // El sensor de obstáculos frena ante una pared vertical. Si es un bordillo
        // transitable, mantener tracción para que la ayuda física pueda levantar el eje.
        if (bordilloDelante && velocidad < 6f)
        {
            handbrake = false;
            acceleration = Mathf.Max(acceleration, 0.45f);
        }
    }

    private static float VelocidadSeguraIA(float distancia, float velocidad)
    {
        float espacioFrenado = Mathf.Max(0f, distancia - 1.4f - Mathf.Abs(velocidad) * 0.25f);
        return Mathf.Sqrt(2f * DeceleracionIA * espacioFrenado);
    }

    private void AplicarVelocidadIA(float objetivo, float velocidad, float giro)
    {
        steering = Mathf.MoveTowards(steering, giro, 0.3f);
        bool sentidosOpuestos = Mathf.Abs(velocidad) > 0.6f && velocidad * objetivo < 0f;
        handbrake = sentidosOpuestos || Mathf.Abs(velocidad) > Mathf.Abs(objetivo) + 0.45f ||
            Mathf.Abs(objetivo) < 0.15f;
        acceleration = handbrake ? 0f : Mathf.Clamp((objetivo - velocidad) * 0.55f, -0.75f, 1f);
    }

    private float DistanciaLibreIA(Vector3 frente, float giro, float sentido, float alcance,
        float velocidad, out Vector3 avance)
    {
        Vector3 escala = transform.lossyScale;
        Vector3 semiejes = Vector3.Scale(chasis.size * 0.5f, escala);
        // Se deja margen lateral y se levanta la base para distinguir bordillos del firme.
        float margenInferior = Mathf.Min(0.35f, semiejes.y * 0.45f);
        Vector3 centro = transform.TransformPoint(chasis.center) + Vector3.up * margenInferior;
        semiejes.x += 0.2f;
        semiejes.y -= margenInferior;
        semiejes.z += 0.1f;
        float distanciaEjes = Mathf.Max(1f, Vector3.Dot(frontLeft.transform.position - rearLeft.transform.position, frente));
        float reduccionGiro = Mathf.Lerp(1f, 0.45f, Mathf.Abs(velocidad) / velocidadMaxima);
        float direccionRueda = giro * maxSteerAngle * reduccionGiro * Mathf.Deg2Rad;
        float gradosPorMetro = Mathf.Tan(direccionRueda) / distanciaEjes * Mathf.Rad2Deg * sentido;
        float recorrida = 0f;
        avance = Vector3.zero;

        while (recorrida < alcance - 0.01f)
        {
            float tramo = Mathf.Min(2f, alcance - recorrida);
            float giroTramo = gradosPorMetro * tramo;
            Quaternion orientacion = Quaternion.AngleAxis(giroTramo * 0.5f, Vector3.up) * Quaternion.LookRotation(frente);
            Vector3 direccion = orientacion * Vector3.forward * sentido;
            float libre = BarrerCarroceria(centro, semiejes, orientacion, direccion, tramo);
            Vector3 desplazamiento = direccion * libre;
            avance += desplazamiento;
            centro += desplazamiento;
            recorrida += libre;
            if (libre < tramo)
                return recorrida;

            frente = Quaternion.AngleAxis(giroTramo, Vector3.up) * frente;
        }
        return recorrida;
    }

    private float BarrerCarroceria(Vector3 centro, Vector3 semiejes, Quaternion orientacion, Vector3 direccion, float tramo)
    {
        RaycastHit[] impactos = obstaculosIA;
        int cantidad = Physics.BoxCastNonAlloc(centro, semiejes, direccion, impactos, orientacion,
            tramo, ~0, QueryTriggerInteraction.Ignore);
        if (cantidad == impactos.Length)
        {
            impactos = Physics.BoxCastAll(centro, semiejes, direccion, orientacion, tramo, ~0,
                QueryTriggerInteraction.Ignore);
            cantidad = impactos.Length;
        }

        float libre = tramo;
        for (int i = 0; i < cantidad; i++)
        {
            RaycastHit hit = impactos[i];
            Transform objeto = hit.collider.transform;
            if (objeto.IsChildOf(transform) || (conductoraIA != null && objeto.IsChildOf(conductoraIA)) ||
                objeto.IsChildOf(objetivoIA.transform) || hit.normal.y > 0.65f)
                continue;

            // Empieza a rodear zombis con margen, antes de que la carrocería llegue a tocarlos.
            float margenZombi = hit.collider.GetComponentInParent<VidaZombi>() != null ? 0.9f : 0f;
            libre = Mathf.Min(libre, Mathf.Max(0f, hit.distance - margenZombi));
        }
        return libre;
    }

    private void OnEnable()
    {
        if (moveAction != null)
            moveAction.action.Enable();

        if (handbrakeAction != null)
            handbrakeAction.action.Enable();
    }

    private void OnDisable()
    {
        LimpiarRutaIA();
        if (audioMotor != null)
            audioMotor.Stop();

        if (moveAction != null)
            moveAction.action.Disable();

        if (handbrakeAction != null)
            handbrakeAction.action.Disable();
    }

    private void Update()
    {
        if (!ocupado)
            return;

        if (objetivoIA != null)
            return;

        Keyboard teclado = Keyboard.current;
        if (moveAction != null)
        {
            Vector2 input = moveAction.action.ReadValue<Vector2>();

            acceleration = input.y;
            steering = input.x;
        }
        else
        {
            acceleration = (teclado?.wKey.isPressed == true ? 1f : 0f)
                - (teclado?.sKey.isPressed == true ? 1f : 0f);
            steering = (teclado?.dKey.isPressed == true ? 1f : 0f)
                - (teclado?.aKey.isPressed == true ? 1f : 0f);
        }

        handbrake = handbrakeAction != null
            ? handbrakeAction.action.IsPressed()
            : teclado?.spaceKey.isPressed == true;

        if (audioMotor != null)
        {
            float velocidad = rb.linearVelocity.magnitude / velocidadMaxima;
            float intensidad = Mathf.Clamp01(velocidad * 0.7f + Mathf.Abs(acceleration) * 0.3f);
            float tonoObjetivo = Mathf.Lerp(0.75f, 1.2f, intensidad);
            audioMotor.pitch = Mathf.MoveTowards(audioMotor.pitch, tonoObjetivo, 2f * Time.deltaTime);
        }
    }

    private void FixedUpdate()
    {
        // Conserva la subida natural por pendientes y recorta los impulsos de choque.
        Vector3 velocidadActual = rb.linearVelocity;
        float subidaPendiente = 0f;
        MedirSubida(frontLeft, velocidadActual, ref subidaPendiente);
        MedirSubida(frontRight, velocidadActual, ref subidaPendiente);
        MedirSubida(rearLeft, velocidadActual, ref subidaPendiente);
        MedirSubida(rearRight, velocidadActual, ref subidaPendiente);
        if (velocidadActual.y > subidaPendiente + 1.8f)
        {
            velocidadActual.y = subidaPendiente + 1.8f;
            rb.linearVelocity = velocidadActual;
        }

        // Motor trasero
        float velocidadLongitudinal = Vector3.Dot(rb.linearVelocity, transform.forward);
        if (objetivoIA != null)
            ActualizarConduccionIA(velocidadLongitudinal);
        bool frenando = !ocupado || handbrake;
        avanceAntesDelContacto = velocidadLongitudinal;
        ComprobarParachoques();
        bool subiendoBordillo = !frenando && Mathf.Abs(acceleration) > 0.1f &&
            AyudarASubirBordillo(velocidadLongitudinal);

        bool limitaMotor = Mathf.Abs(velocidadLongitudinal) >= velocidadMaxima &&
            velocidadLongitudinal * acceleration > 0f;
        float traccion = subiendoBordillo ? 1.5f : 1f;
        float parMotor = frenando || limitaMotor ? 0f : acceleration * motorForce * traccion;
        rearLeft.motorTorque = parMotor;
        rearRight.motorTorque = parMotor;

        // Dirección delantera
        float factorDireccion = Mathf.Lerp(1f, 0.45f, Mathf.Abs(velocidadLongitudinal) / velocidadMaxima);
        float steerAngle = steering * maxSteerAngle * factorDireccion;

        frontLeft.steerAngle = steerAngle;
        frontRight.steerAngle = steerAngle;

        // Frenado
        float brake = frenando ? brakeForce : 0f;

        frontLeft.brakeTorque = brake;
        frontRight.brakeTorque = brake;
        rearLeft.brakeTorque = brake;
        rearRight.brakeTorque = brake;

        // Actualizar ruedas visuales
        UpdateWheel(frontLeft, frontLeftModel);
        UpdateWheel(frontRight, frontRightModel);
        UpdateWheel(rearLeft, rearLeftModel);
        UpdateWheel(rearRight, rearRightModel);
    }

    private static void MedirSubida(WheelCollider rueda, Vector3 velocidad, ref float subida)
    {
        if (!rueda.GetGroundHit(out WheelHit contacto) || contacto.normal.y < 0.75f ||
            contacto.collider.attachedRigidbody != null)
            return;

        Vector3 normal = contacto.normal;
        float vertical = -(velocidad.x * normal.x + velocidad.z * normal.z) / normal.y;
        subida = Mathf.Max(subida, vertical);
    }

    private bool AyudarASubirBordillo(float velocidad)
    {
        if ((!frontLeft.isGrounded && !frontRight.isGrounded && !rearLeft.isGrounded && !rearRight.isGrounded) ||
            alturaBordillo <= 0f || velocidad * acceleration < -0.5f ||
            Vector3.Dot(transform.up, Vector3.up) < 0.85f)
            return false;

        Vector3 direccion = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        direccion *= Mathf.Sign(acceleration);
        float alcance = 0.85f + Mathf.Abs(velocidad) * 0.1f;
        float altura = 0f;
        Vector3 apoyo = Vector3.zero;
        int ruedas = 0;

        float alcanceDelantero = alcance;
        float alcanceTrasero = alcance;
        // Detecta antes del contacto del parachoques, tanto para el jugador como para la IA.
        float mitadLargo = chasis.size.z * 0.5f * Mathf.Abs(transform.lossyScale.z);
        Vector3 extremo = transform.TransformPoint(chasis.center) + direccion * mitadLargo;
        WheelCollider ruedaGuia = acceleration > 0f ? frontLeft : rearLeft;
        float sobresale = Mathf.Max(0f, Vector3.Dot(extremo - ruedaGuia.transform.position, direccion));
        if (acceleration > 0f)
            alcanceDelantero += sobresale;
        else
            alcanceTrasero += sobresale;

        ComprobarBordillo(frontLeft, direccion, alcanceDelantero, ref altura, ref apoyo, ref ruedas);
        ComprobarBordillo(frontRight, direccion, alcanceDelantero, ref altura, ref apoyo, ref ruedas);
        ComprobarBordillo(rearLeft, direccion, alcanceTrasero, ref altura, ref apoyo, ref ruedas);
        ComprobarBordillo(rearRight, direccion, alcanceTrasero, ref altura, ref apoyo, ref ruedas);
        if (ruedas == 0)
            return false;

        apoyo /= ruedas;
        float velocidadVertical = Vector3.Dot(rb.GetPointVelocity(apoyo), Vector3.up);
        float impulso = Mathf.Clamp((altura * 3f - velocidadVertical) * 10f, 0f, 12f);
        rb.AddForce(Vector3.up * impulso, ForceMode.Acceleration);
        return true;
    }

    private void ComprobarBordillo(WheelCollider rueda, Vector3 direccion, float alcance,
        ref float altura, ref Vector3 apoyo, ref int ruedas)
    {
        if (rueda == null || !rueda.enabled)
            return;

        float desnivel = DetectarBordillo(rueda, direccion, alcance);
        if (desnivel <= 0f)
            return;

        altura = Mathf.Max(altura, desnivel);
        apoyo += rueda.transform.position;
        ruedas++;
    }

    private float DetectarBordillo(WheelCollider rueda, Vector3 direccion, float alcance)
    {
        if (rueda == null || !rueda.enabled || alturaBordillo <= 0f)
            return 0f;

        // Usa el contacto real de la rueda cuando existe. Si la rueda queda colgando
        // contra el bordillo, busca el suelo justo detrás para conservar la referencia.
        Vector3 puntoSuelo;
        if (rueda.GetGroundHit(out WheelHit contacto) && contacto.normal.y >= 0.75f)
        {
            puntoSuelo = contacto.point;
        }
        else
        {
            Vector3 sondaSuelo = rueda.transform.position - direccion * 0.3f + Vector3.up * 0.5f;
            if (!ProyectilEnergia.BuscarImpacto(sondaSuelo, Vector3.down, rueda.radius + 1f,
                transform, conductoraIA, out RaycastHit suelo) || suelo.normal.y < 0.75f)
                return 0f;
            puntoSuelo = suelo.point;
        }

        Vector3 origen = puntoSuelo + Vector3.up * 0.055f;
        if (!ProyectilEnergia.BuscarImpacto(origen, direccion, alcance, transform, conductoraIA, out RaycastHit frente) ||
            Mathf.Abs(frente.normal.y) > 0.6f ||
            (frente.collider.attachedRigidbody != null && !frente.collider.attachedRigidbody.isKinematic) ||
            frente.collider.GetComponentInParent<VidaZombi>() != null ||
            frente.collider.GetComponentInParent<AlarmaVehiculo>() != null)
            return 0f;

        Vector3 encima = frente.point + direccion * 0.14f;
        encima.y = puntoSuelo.y + alturaBordillo + 0.05f;
        if (!ProyectilEnergia.BuscarImpacto(encima, Vector3.down, alturaBordillo + 0.1f,
            transform, conductoraIA, out RaycastHit cima) || cima.normal.y < 0.8f ||
            (cima.collider.attachedRigidbody != null && !cima.collider.attachedRigidbody.isKinematic))
            return 0f;

        float desnivel = cima.point.y - puntoSuelo.y;
        return desnivel >= 0.06f && desnivel <= alturaBordillo ? desnivel : 0f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (ocupado)
            collision.collider.GetComponentInParent<AlarmaVehiculo>()?.Activar();

        ComprobarAtropelloJugador(collision.collider);
        ComprobarAtropello(collision);
        ReproducirGolpeFuerte(collision);
        AbollarPorChoque(collision);
    }

    private void ReproducirGolpeFuerte(Collision collision)
    {
        if (sonidoGolpeFuerte == null || audioGolpe == null || Time.time < siguienteSonidoGolpe ||
            collision.contactCount == 0 || collision.relativeVelocity.magnitude < 2.5f ||
            collision.collider is TerrainCollider ||
            collision.collider.GetComponentInParent<VidaZombi>() != null ||
            collision.collider.GetComponentInParent<PlayerController>() != null)
            return;

        ContactPoint contacto = collision.GetContact(0);
        if (Mathf.Abs(contacto.normal.y) > 0.75f)
            return;

        siguienteSonidoGolpe = Time.time + 0.45f;
        float fuerzaImpacto = Mathf.InverseLerp(2.5f, 14f, collision.relativeVelocity.magnitude);
        audioGolpe.pitch = Random.Range(0.96f, 1.04f);
        audioGolpe.PlayOneShot(sonidoGolpeFuerte, Mathf.Lerp(0.85f, 1f, fuerzaImpacto));
    }

    private void PrepararCarroceriaDeformable()
    {
        foreach (MeshFilter filtro in GetComponentsInChildren<MeshFilter>(true))
        {
            if (filtro.sharedMesh == null || !filtro.sharedMesh.isReadable ||
                EsPiezaNoDeformable(filtro.transform))
                continue;

            Mesh copia = Instantiate(filtro.sharedMesh);
            copia.name = filtro.sharedMesh.name + " (abollable)";
            filtro.sharedMesh = copia;
            Vector3[] vertices = copia.vertices;
            carroceriaDeformable.Add(new MallaDeformable
            {
                malla = copia,
                transformacion = filtro.transform,
                originales = (Vector3[])vertices.Clone(),
                vertices = vertices
            });
        }
    }

    private static bool EsPiezaNoDeformable(Transform pieza)
    {
        string nombre = pieza.name.ToLowerInvariant();
        return nombre.Contains("wheel") || nombre.Contains("rueda") || nombre.Contains("window") ||
            nombre.Contains("light") || nombre.Contains("mirror") || nombre.Contains("seat") ||
            nombre.Contains("steering") || nombre.Contains("dashboard") || nombre.Contains("engine") ||
            nombre.Contains("spring") || nombre.Contains("shock") || nombre.Contains("axle") ||
            nombre.Contains("brake") || nombre.Contains("hub") || nombre.Contains("cardan");
    }

    private void AbollarPorChoque(Collision collision)
    {
        float velocidadUmbral = velocidadMinimaAbolladura > 0f ? velocidadMinimaAbolladura : 0.8f;
        float radio = radioAbolladura > 0.05f ? radioAbolladura : 1.05f;
        float fuerza = fuerzaAbolladura > 0.01f ? fuerzaAbolladura : 0.28f;
        float limite = deformacionMaxima > 0.02f ? deformacionMaxima : 0.5f;
        if (Time.time < siguienteAbolladura || collision.contactCount == 0 ||
            collision.relativeVelocity.magnitude < velocidadUmbral ||
            collision.collider.GetComponentInParent<VidaZombi>() != null ||
            collision.collider.GetComponentInParent<PlayerController>() != null)
            return;

        ContactPoint mejorContacto = collision.GetContact(0);
        float mejorLateralidad = 1f - Mathf.Abs(mejorContacto.normal.y);
        for (int i = 1; i < collision.contactCount; i++)
        {
            ContactPoint candidato = collision.GetContact(i);
            float lateralidad = 1f - Mathf.Abs(candidato.normal.y);
            if (lateralidad > mejorLateralidad)
            {
                mejorContacto = candidato;
                mejorLateralidad = lateralidad;
            }
        }
        if (mejorLateralidad < 0.3f)
            return;

        siguienteAbolladura = Time.time + 0.12f;
        float intensidad = Mathf.Clamp01((collision.relativeVelocity.magnitude - velocidadUmbral) / 10f);
        float hundimiento = fuerza * Mathf.Lerp(0.55f, 1f, intensidad);
        Vector3 direccionMundo = (transform.TransformPoint(chasis.center) - mejorContacto.point).normalized;

        foreach (MallaDeformable datos in carroceriaDeformable)
        {
            bool modificada = false;
            Vector3 direccionLocal = datos.transformacion.InverseTransformDirection(direccionMundo).normalized;
            for (int i = 0; i < datos.vertices.Length; i++)
            {
                Vector3 verticeMundo = datos.transformacion.TransformPoint(datos.vertices[i]);
                float distancia = Vector3.Distance(verticeMundo, mejorContacto.point);
                if (distancia >= radio)
                    continue;

                float caida = 1f - distancia / radio;
                Vector3 nuevo = datos.vertices[i] + direccionLocal * (hundimiento * caida * caida);
                Vector3 deformacion = nuevo - datos.originales[i];
                if (deformacion.magnitude > limite)
                    nuevo = datos.originales[i] + deformacion.normalized * limite;
                datos.vertices[i] = nuevo;
                modificada = true;
            }

            if (!modificada)
                continue;
            datos.malla.vertices = datos.vertices;
            datos.malla.RecalculateNormals();
            datos.malla.RecalculateBounds();
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        ComprobarAtropelloJugador(collision.collider);
        ComprobarAtropello(collision);
        AbollarPorChoque(collision);
    }

    private void ComprobarAtropelloJugador(Collider contacto)
    {
        if (objetivoIA == null || atropelloIA || Mathf.Abs(avanceAntesDelContacto) < 1.5f ||
            !contacto.transform.IsChildOf(objetivoIA.transform) || objetivoIA.DentroVehiculo)
            return;

        atropelloIA = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void ComprobarAtropello(Collision collision)
    {
        if (!PuedeAtropellar())
            return;

        float frenteChasis = chasis.center.z + chasis.size.z * 0.5f;
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contacto = collision.GetContact(i);
            if (contacto.thisCollider != chasis ||
                Vector3.Dot(contacto.normal, transform.forward) > -0.35f ||
                transform.InverseTransformPoint(contacto.point).z < frenteChasis - 0.2f)
                continue;

            gestorEnemigos.Eliminar(contacto.otherCollider.transform, rb);
            return;
        }
    }

    private bool PuedeAtropellar()
    {
        return ocupado && gestorEnemigos != null && gestorEnemigos.isActiveAndEnabled &&
            (avanceAntesDelContacto >= 0.15f ||
             (avanceAntesDelContacto >= -0.15f && acceleration > 0f));
    }

    private void ComprobarParachoques()
    {
        if (!PuedeAtropellar())
            return;

        Quaternion rotacion = rb.rotation;
        Vector3 frente = chasis.center + Vector3.forward * (chasis.size.z * 0.5f);
        Vector3 parachoques = rb.position + rotacion * frente;
        float alcance = 0.25f + Mathf.Max(0f, avanceAntesDelContacto) * Time.fixedDeltaTime;
        Vector3 centro = parachoques + rotacion * Vector3.forward * (alcance * 0.5f);
        Vector3 semiejes = new Vector3(chasis.size.x * 0.47f, chasis.size.y * 0.5f, alcance * 0.5f);
        int cantidad = Physics.OverlapBoxNonAlloc(centro, semiejes, contactosFrontales, rotacion,
            ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < cantidad; i++)
        {
            Collider contacto = contactosFrontales[i];
            Transform enemigo = gestorEnemigos.ObtenerZombi(contacto.transform);
            if (enemigo == null)
                continue;

            Vector3 desplazamiento = contacto.ClosestPoint(parachoques) - parachoques;
            if (desplazamiento.sqrMagnitude > 0.0001f &&
                ProyectilEnergia.BuscarImpacto(parachoques, desplazamiento.normalized,
                    desplazamiento.magnitude, transform, null, out RaycastHit impacto) &&
                !impacto.collider.transform.IsChildOf(enemigo))
                continue;

            gestorEnemigos.Eliminar(enemigo, rb);
        }
    }

    private void UpdateWheel(WheelCollider wheel, Transform model)
    {
        if (wheel == null || !wheel.enabled || model == null)
            return;

        wheel.GetWorldPose(out Vector3 position, out Quaternion rotation);

        model.position = position;
        model.rotation = rotation;
    }

    private void OnDestroy()
    {
        foreach (SphereCollider zona in zonasNeumatico)
            if (zona != null)
                zonasImpactoNeumaticos.Remove(zona);
    }
}
