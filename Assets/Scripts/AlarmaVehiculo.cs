using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class AlarmaVehiculo : MonoBehaviour
{
    [SerializeField] private AudioClip sirena;
    [SerializeField, Min(0.1f)] private float duracion = 10f;
    [SerializeField, Min(1f)] private float radioAtraccion = 30f;

    private static readonly List<AlarmaVehiculo> alarmasActivas = new List<AlarmaVehiculo>();
    private AudioSource fuente;
    private BoxCollider carroceria;

    private void Awake()
    {
        carroceria = GetComponent<BoxCollider>();
        fuente = gameObject.AddComponent<AudioSource>();
        fuente.playOnAwake = false;
        fuente.loop = true;
        fuente.clip = sirena;
        fuente.volume = 0.8f;
        fuente.spatialBlend = 1f;
        fuente.rolloffMode = AudioRolloffMode.Linear;
        fuente.minDistance = 8f;
        fuente.maxDistance = radioAtraccion + 8f;
    }

    public void Activar()
    {
        if (!isActiveAndEnabled || sirena == null || alarmasActivas.Contains(this))
            return;

        alarmasActivas.Add(this);
        fuente.Play();
        StartCoroutine(ApagarTrasSonar());
    }

    private IEnumerator ApagarTrasSonar()
    {
        yield return new WaitForSeconds(duracion);
        Apagar();
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        Apagar();
    }

    private void Apagar()
    {
        if (alarmasActivas.Remove(this))
            fuente.Stop();
    }

    public static bool BuscarObjetivo(Vector3 origen, out Vector3 objetivo)
    {
        objetivo = default;
        float distanciaMinima = float.PositiveInfinity;
        foreach (AlarmaVehiculo alarma in alarmasActivas)
        {
            float distancia = (alarma.transform.position - origen).sqrMagnitude;
            if (distancia > alarma.radioAtraccion * alarma.radioAtraccion || distancia >= distanciaMinima)
                continue;

            distanciaMinima = distancia;
            objetivo = alarma.carroceria.ClosestPoint(origen);
        }

        return distanciaMinima < float.PositiveInfinity;
    }
}
