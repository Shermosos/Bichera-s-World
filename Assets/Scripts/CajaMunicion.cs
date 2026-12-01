using System.Collections.Generic;
using UnityEngine;

public sealed class CajaMunicion : MonoBehaviour
{
    private const float Distancia = 2.4f;
    private const float TiempoAbierta = 2f;
    private static readonly List<CajaMunicion> cajas = new();

    [SerializeField] private Transform tapa;
    [SerializeField] private float anguloApertura = -105f;
    [SerializeField] private AudioClip sonidoApertura;

    private AudioSource audioApertura;
    private Quaternion rotacionCerrada;
    private float cerrarEn;

    internal static IReadOnlyList<CajaMunicion> Cajas => cajas;

    private void Awake()
    {
        rotacionCerrada = tapa.localRotation;
        if (sonidoApertura != null)
        {
            audioApertura = gameObject.AddComponent<AudioSource>();
            audioApertura.playOnAwake = false;
            audioApertura.spatialBlend = 1f;
            audioApertura.rolloffMode = AudioRolloffMode.Linear;
            audioApertura.minDistance = 5f;
            audioApertura.maxDistance = 18f;
            audioApertura.clip = sonidoApertura;
        }
    }

    private void OnEnable() => cajas.Add(this);

    private void OnDisable()
    {
        cajas.Remove(this);
        Cerrar();
    }

    private void Update()
    {
        if (cerrarEn > 0f && Time.time >= cerrarEn)
            Cerrar();
    }

    internal static CajaMunicion BuscarCercana(Vector3 posicion)
    {
        CajaMunicion cercana = null;
        float mejorDistancia = Distancia * Distancia;
        foreach (CajaMunicion caja in cajas)
        {
            if (caja.cerrarEn > 0f)
                continue;

            float distancia = (caja.transform.position - posicion).sqrMagnitude;
            if (distancia <= mejorDistancia)
            {
                cercana = caja;
                mejorDistancia = distancia;
            }
        }

        return cercana;
    }

    internal void Abrir()
    {
        tapa.localRotation = rotacionCerrada * Quaternion.Euler(anguloApertura, 0f, 0f);
        cerrarEn = Time.time + TiempoAbierta;
        if (audioApertura != null)
            audioApertura.Play();
    }

    private void Cerrar()
    {
        cerrarEn = 0f;
        tapa.localRotation = rotacionCerrada;
    }
}
