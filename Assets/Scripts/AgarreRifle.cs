using System;
using UnityEngine;

[Serializable]
internal sealed class AgarreRifle
{
    [SerializeField] private Transform munecaDerecha;
    [SerializeField] private Transform munecaIzquierda;

    private const float MargenCarrera = 0.003f;
    private const float DuracionCambioAgarre = 0.22f;

    private Brazo derecho;
    private Brazo izquierdo;
    private float transicionCarrera;
    private bool adaptado;
    private Transform raizAvatar;
    private Vector3 hombrosReposo;

    internal bool Disponible => derecho != null && izquierdo != null;
    internal float EscalaAvatar => adaptado ? derecho.EscalaAdaptada : 1f;

    internal AgarreRifle ParaAvatar(Animator animador)
    {
        if (!Disponible)
            return null;

        AgarreRifle nuevo = new AgarreRifle
        {
            munecaDerecha = munecaDerecha,
            munecaIzquierda = munecaIzquierda,
            adaptado = true
        };
        nuevo.Inicializar(animador, this);
        return nuevo.Disponible ? nuevo : null;
    }

    internal void Soltar()
    {
        derecho?.PosarDedos(0f);
        izquierdo?.PosarDedos(0f);
        transicionCarrera = 0f;
    }

    internal void Inicializar(Animator animador, AgarreRifle referencia = null)
    {
        if (munecaDerecha == null || munecaIzquierda == null || animador == null ||
            animador.avatar == null || !animador.avatar.isValid || !animador.isHuman)
            return;

        derecho = Brazo.Crear(animador, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal, referencia?.derecho);
        izquierdo = Brazo.Crear(animador, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal, referencia?.izquierdo);
        if (Disponible)
        {
            raizAvatar = animador.transform;
            hombrosReposo = raizAvatar.InverseTransformPoint(
                (derecho.Hombro.position + izquierdo.Hombro.position) * 0.5f);
        }
    }

    internal void Colocar(Transform rifle, Transform camara, Vector3 desplazamiento, Quaternion giro, bool corriendo)
    {
        transicionCarrera = Mathf.MoveTowards(transicionCarrera, corriendo ? 1f : 0f,
            Time.deltaTime / DuracionCambioAgarre);
        float carrera = Mathf.SmoothStep(0f, 1f, transicionCarrera);
        float apoyo = 1f - carrera;
        Vector3 hombrosAnimados = (derecho.Hombro.position + izquierdo.Hombro.position) * 0.5f;
        Vector3 hombros = Vector3.Lerp(raizAvatar.TransformPoint(hombrosReposo), hombrosAnimados, carrera);
        Vector3 postura = Vector3.Lerp(new Vector3(0.17f, 0.15f, 0.40f),
            new Vector3(0.24f, 0.08f, 0.36f), carrera);
        Vector3 offset = adaptado
            ? camara.rotation * (postura + desplazamiento) * EscalaAvatar
            : camara.TransformVector(postura + desplazamiento);
        Vector3 posicionDerecha = Vector3.Lerp(hombros + offset, derecho.AjustarAlcance(hombros + offset), carrera);

        rifle.rotation = camara.rotation * giro * Quaternion.Euler(9f * carrera, 0f, 0f);
        rifle.position += posicionDerecha - munecaDerecha.position;

        Vector3 codoDerecho = camara.rotation * new Vector3(0.65f, -1f, 0f);
        Vector3 codoIzquierdo = camara.rotation * new Vector3(-0.48f, -1f, -0.28f);
        if (apoyo > 0f)
        {
            // Separa la palma del guardamanos antes de mezclarla con el balanceo.
            Vector3 salida = rifle.TransformVector(new Vector3(-0.035f, -0.035f, 0f)) *
                Mathf.Sin(Mathf.PI * carrera);
            Vector3 contacto = munecaIzquierda.position + salida;
            Vector3 ajuste = (izquierdo.AjustarAlcance(contacto) - contacto) * apoyo;
            rifle.position += ajuste * carrera;
            izquierdo.Colocar(contacto + ajuste, munecaIzquierda.rotation * izquierdo.GiroAvatar, codoIzquierdo, apoyo);
        }

        derecho.Colocar(munecaDerecha.position, munecaDerecha.rotation * derecho.GiroAvatar, codoDerecho);
        derecho.PosarDedos(1f);
        izquierdo.PosarDedos(apoyo);
        if (apoyo == 0f)
        {
            Bounds rifleYManoDerecha = derecho.LimitesMano(rifle);
            rifleYManoDerecha.Encapsulate(new Vector3(0.018f, 0f, -0.375f));
            rifleYManoDerecha.Encapsulate(new Vector3(0.081f, 0.295f, 0.479f));
            izquierdo.SepararDuranteCarrera(rifle, rifleYManoDerecha, codoIzquierdo);
        }
    }

    private sealed class Brazo
    {
        internal readonly Transform Hombro;
        private readonly Transform codo;
        private readonly Transform mano;
        private readonly float largoBrazo;
        private readonly float largoAntebrazo;
        private readonly Quaternion rotacionMunecaReposo;
        private readonly Transform[] dedos = new Transform[15];
        private readonly Quaternion[] dedosAnimados = new Quaternion[15];
        private readonly Quaternion[] dedosEnAgarre = new Quaternion[15];
        private readonly Quaternion[] ultimoAgarre = new Quaternion[15];
        private readonly Vector3[] ejesFlexion = new Vector3[15];
        private Quaternion orientacionPalma = Quaternion.identity;
        private float largoPalma;
        private float proporcionPalma = 1f;
        private bool dedosPosados;
        internal Quaternion GiroAvatar { get; private set; } = Quaternion.identity;
        internal float EscalaAdaptada => mano.lossyScale.x * proporcionPalma;

        private Brazo(Transform hombro, Transform codo, Transform mano)
        {
            Hombro = hombro;
            this.codo = codo;
            this.mano = mano;
            largoBrazo = codo.localPosition.magnitude;
            largoAntebrazo = mano.localPosition.magnitude;
            rotacionMunecaReposo = mano.localRotation;
        }

        internal static Brazo Crear(Animator animador, HumanBodyBones huesoHombro,
            HumanBodyBones huesoCodo, HumanBodyBones huesoMano, HumanBodyBones pulgar, Brazo referencia)
        {
            Transform hombro = animador.GetBoneTransform(huesoHombro);
            Transform codo = animador.GetBoneTransform(huesoCodo);
            Transform mano = animador.GetBoneTransform(huesoMano);
            if (hombro == null || codo == null || mano == null)
                return null;

            Brazo brazo = new Brazo(hombro, codo, mano);
            bool esDerecha = pulgar == HumanBodyBones.RightThumbProximal;
            Vector3 flexion = esDerecha ? new Vector3(-22f, -58f, -40f) : new Vector3(-15f, -33f, -24f);
            Transform indice = animador.GetBoneTransform(pulgar + 3);
            Transform medio = animador.GetBoneTransform(pulgar + 6);
            Transform menique = animador.GetBoneTransform(pulgar + 12);
            if (indice != null && medio != null && menique != null)
            {
                Vector3 largo = mano.InverseTransformPoint(medio.position);
                Vector3 ancho = mano.InverseTransformVector(indice.position - menique.position);
                if (largo.sqrMagnitude > 0.000001f && Vector3.Cross(largo.normalized, ancho).sqrMagnitude > 0.000001f)
                {
                    // La dirección de la palma y de los nudillos es común a ambos esqueletos.
                    brazo.orientacionPalma = Quaternion.LookRotation(largo, ancho);
                    brazo.largoPalma = largo.magnitude;
                }
            }

            if (referencia != null && referencia.largoPalma > 0f && brazo.largoPalma > 0f)
            {
                brazo.GiroAvatar = referencia.orientacionPalma * Quaternion.Inverse(brazo.orientacionPalma);
                brazo.proporcionPalma = brazo.largoPalma / referencia.largoPalma;
            }

            Quaternion aPalmaAvatar = Quaternion.Inverse(brazo.GiroAvatar);
            SkeletonBone[] esqueleto = referencia != null ? animador.avatar.humanDescription.skeleton : null;
            for (int i = 0; i < brazo.dedos.Length; i++)
            {
                Transform falange = animador.GetBoneTransform(pulgar + i);
                if (falange == null)
                    continue;

                float angulo = flexion[i % 3];
                if (i < 3)
                    angulo *= esDerecha ? 0.25f : 0.62f;
                else if (i < 6)
                    angulo *= esDerecha ? 0.55f : 0.78f;

                brazo.dedos[i] = falange;
                brazo.dedosAnimados[i] = falange.localRotation;
                brazo.ejesFlexion[i] = mano.InverseTransformDirection(falange.forward);
                Vector3 eje = referencia != null && referencia.dedos[i] != null
                    ? falange.InverseTransformDirection(mano.TransformDirection(aPalmaAvatar * referencia.ejesFlexion[i]))
                    : Vector3.forward;
                Quaternion neutra = falange.localRotation;
                if (esqueleto != null)
                {
                    int hueso = Array.FindIndex(esqueleto, entrada => entrada.name == falange.name);
                    if (hueso >= 0)
                        neutra = esqueleto[hueso].rotation;
                }

                Quaternion giroDedo = neutra * Quaternion.AngleAxis(angulo, eje);
                if (!esDerecha && i == 0)
                {
                    // Eleva la base del pulgar hacia el guardamanos en la pose de apoyo.
                    Vector3 ejePulgar = new Vector3(-0.766f, 0f, 0.643f);
                    if (referencia != null)
                        ejePulgar = falange.parent.InverseTransformDirection(mano.TransformDirection(aPalmaAvatar * ejePulgar));
                    giroDedo = Quaternion.AngleAxis(-6f, ejePulgar) * giroDedo;
                }

                brazo.dedosEnAgarre[i] = giroDedo;
            }

            return brazo;
        }

        internal void PosarDedos(float peso)
        {
            if (peso == 0f && !dedosPosados)
                return;

            for (int i = 0; i < dedos.Length; i++)
            {
                Transform falange = dedos[i];
                if (falange == null)
                    continue;

                if (!dedosPosados || Quaternion.Angle(falange.localRotation, ultimoAgarre[i]) > 0.1f)
                    dedosAnimados[i] = falange.localRotation;

                ultimoAgarre[i] = Quaternion.Slerp(dedosAnimados[i], dedosEnAgarre[i], peso);
                falange.localRotation = ultimoAgarre[i];
            }

            dedosPosados = peso > 0f;
        }

        internal Bounds LimitesMano(Transform rifle)
        {
            Bounds limites = new Bounds(rifle.InverseTransformPoint(mano.position), Vector3.zero);
            foreach (Transform falange in dedos)
            {
                if (falange == null)
                    continue;

                limites.Encapsulate(rifle.InverseTransformPoint(falange.position));
                if (falange.childCount == 0)
                {
                    Vector3 punta = falange.position + (falange.position - falange.parent.position) * 0.55f;
                    limites.Encapsulate(rifle.InverseTransformPoint(punta));
                }
            }

            limites.Expand(0.024f * mano.lossyScale.x / rifle.lossyScale.x);
            return limites;
        }

        internal Vector3 AjustarAlcance(Vector3 objetivo)
        {
            float alcance = (largoBrazo + largoAntebrazo) * Hombro.lossyScale.x;
            return Hombro.position + Vector3.ClampMagnitude(objetivo - Hombro.position, alcance * 0.98f);
        }

        internal void SepararDuranteCarrera(Transform rifle, Bounds obstaculo, Vector3 direccionCodo)
        {
            Bounds limites = LimitesMano(rifle);
            if (!limites.Intersects(obstaculo))
                return;

            float desplazamiento = obstaculo.min.x - limites.max.x - MargenCarrera;
            Colocar(mano.position + rifle.TransformVector(Vector3.right * desplazamiento),
                mano.rotation, direccionCodo);
        }

        internal void Colocar(Vector3 objetivo, Quaternion rotacionObjetivo, Vector3 direccionCodo, float peso = 1f)
        {
            Quaternion hombroAnimado = Hombro.localRotation;
            Quaternion codoAnimado = codo.localRotation;
            Quaternion manoAnimada = mano.localRotation;
            Vector3 origen = Hombro.position;
            Vector3 haciaMuneca = objetivo - origen;
            Vector3 direccion = haciaMuneca.sqrMagnitude > 0.000001f
                ? haciaMuneca.normalized : (mano.position - origen).normalized;
            float brazo = Vector3.Distance(origen, codo.position);
            float antebrazo = Vector3.Distance(codo.position, mano.position);

            // El triángulo hombro-codo-muñeca conserva la longitud de los dos huesos.
            float distancia = Mathf.Clamp(haciaMuneca.magnitude,
                Mathf.Abs(brazo - antebrazo) + 0.001f, brazo + antebrazo - 0.001f);
            float proyeccion = (brazo * brazo - antebrazo * antebrazo + distancia * distancia) /
                (2f * distancia);
            float alturaCodo = Mathf.Sqrt(Mathf.Max(0f, brazo * brazo - proyeccion * proyeccion));
            Vector3 codoAnimacion = (codo.position - origen).normalized;
            Vector3 lateral = Vector3.ProjectOnPlane(
                direccionCodo.normalized + codoAnimacion * 0.25f, direccion).normalized;
            Vector3 posicionCodo = origen + direccion * proyeccion + lateral * alturaCodo;

            Hombro.rotation = Quaternion.FromToRotation(codo.position - origen, posicionCodo - origen) *
                Hombro.rotation;
            Vector3 muneca = origen + direccion * distancia;
            // El antebrazo acompaña el giro para mantener la mano alineada con el punto de contacto.
            Quaternion antebrazoOrientado = rotacionObjetivo * Quaternion.Inverse(rotacionMunecaReposo);
            codo.rotation = Quaternion.FromToRotation(
                antebrazoOrientado * mano.localPosition, muneca - codo.position) * antebrazoOrientado;
            mano.rotation = rotacionObjetivo;

            if (peso < 1f)
            {
                Hombro.localRotation = Quaternion.Slerp(hombroAnimado, Hombro.localRotation, peso);
                codo.localRotation = Quaternion.Slerp(codoAnimado, codo.localRotation, peso);
                mano.localRotation = Quaternion.Slerp(manoAnimada, mano.localRotation, peso);
            }
        }
    }
}
