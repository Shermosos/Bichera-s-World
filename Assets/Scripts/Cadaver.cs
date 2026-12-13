using UnityEngine;

public sealed class Cadaver : MonoBehaviour
{
    private const float DistanciaRetirada = 30f;
    private Animator animador;
    private Renderer[] mallas;
    private float revisarDesde;
    private readonly Plane[] planos = new Plane[6];

    internal void EsperarCaida(float segundos)
    {
        mallas = GetComponentsInChildren<Renderer>();
        revisarDesde = Time.time + segundos;
    }

    private void LateUpdate()
    {
        if (Time.time < revisarDesde)
            return;
        revisarDesde = Time.time + 0.2f;
        Camera vista = Camera.main;
        if (vista == null || (vista.transform.position - transform.position).sqrMagnitude <=
            DistanciaRetirada * DistanciaRetirada)
            return;
        GeometryUtility.CalculateFrustumPlanes(vista, planos);
        foreach (Renderer malla in mallas)
            if (malla != null && malla.enabled && GeometryUtility.TestPlanesAABB(planos, malla.bounds))
                return;
        Destroy(gameObject);
    }

    internal void ActivarFisica(Animator avatar, Rigidbody vehiculo)
    {
        animador = avatar;
        Rigidbody cuerpo = GetComponent<Rigidbody>();
        if (cuerpo == null)
            cuerpo = gameObject.AddComponent<Rigidbody>();
        cuerpo.constraints = RigidbodyConstraints.FreezeRotation;
        // Las zonas sólidas siguen la pose de Fall Flat y comparten el mismo cuerpo físico.
        bool tieneCadera = AgregarZonaDeContacto(HumanBodyBones.Hips, 0.22f);
        if (tieneCadera)
        {
            AgregarZonaDeContacto(HumanBodyBones.Chest, 0.22f);
            AgregarZonaDeContacto(HumanBodyBones.Head, 0.15f);
            AgregarZonaDeContacto(HumanBodyBones.LeftFoot, 0.09f);
            AgregarZonaDeContacto(HumanBodyBones.RightFoot, 0.09f);
        }
        else
        {
            var capsula = gameObject.AddComponent<CapsuleCollider>();
            capsula.center = Vector3.up * 0.85f;
            capsula.height = 1.7f;
            capsula.radius = 0.25f;
        }

        cuerpo.mass = 70f;
        cuerpo.isKinematic = false;
        cuerpo.useGravity = true;
        cuerpo.interpolation = RigidbodyInterpolation.Interpolate;
        cuerpo.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        cuerpo.linearVelocity = Vector3.ProjectOnPlane(
            vehiculo.GetPointVelocity(transform.position), Vector3.up);
    }

    private bool AgregarZonaDeContacto(HumanBodyBones hueso, float radio)
    {
        if (animador == null || !animador.isHuman)
            return false;
        Transform parte = animador.GetBoneTransform(hueso);
        if (parte == null)
            return false;

        var zona = parte.gameObject.AddComponent<SphereCollider>();
        Vector3 escala = parte.lossyScale;
        float factor = Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.y), Mathf.Abs(escala.z));
        zona.radius = radio / Mathf.Max(factor, 0.001f);
        return true;
    }

}
