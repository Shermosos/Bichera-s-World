using UnityEngine;
using UnityEngine.UI;

public class AjustesVolumen : MonoBehaviour
{
    private const string ClaveVolumen = "volumen";

    public Slider sliderVolumen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CargarVolumen()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(ClaveVolumen, 1f);
    }

    private void Start()
    {
        sliderVolumen.SetValueWithoutNotify(AudioListener.volume);
        sliderVolumen.onValueChanged.AddListener(CambiarVolumen);
    }

    private void OnDestroy()
    {
        sliderVolumen.onValueChanged.RemoveListener(CambiarVolumen);
    }

    public void CambiarVolumen(float valor)
    {
        AudioListener.volume = valor;
        PlayerPrefs.SetFloat(ClaveVolumen, valor);
    }
}
