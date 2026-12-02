using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class DialogosCivil : MonoBehaviour
{
    internal enum Evento { Paseo, Llegada, Peligro, Refugio, Fin, Control, Regreso }

    // Cada fila contiene las siete situaciones de una personalidad, en el orden de Evento.
    private static readonly string[][] Personajes =
    {
        new[] {
            "Me falta harina para mañana.|Mi horno lleva despierto desde las cinco.|Hoy invito yo al café.",
            "¡Cierro la panadería, vienen zombis!|¡Dejad las bolsas y corred!|¡Eso no es la cola del pan!",
            "¡Ni con la pala del horno paro a ese!|¡Que alguien cierre esa calle!|¡Hoy no pienso ser la merienda!",
            "Aquí podríamos repartir algo de pan.|¿Todo el mundo ha comido?|Esperemos juntos, queda sitio.",
            "¡Se acabó! Mañana habrá pan recién hecho.|Te debo una bandeja de bollos.|Por fin puedo abrir el negocio.",
            "¿Quién está moviendo mis piernas?|¡Con cuidado, que tengo masa esperando!|Bueno, tú guía y yo pongo el desayuno.",
            "Voy a comprobar cómo quedó el horno.|Espero que no se haya quemado nada.|Mi calle ya huele a hogar."
        },
        new[] {
            "Tengo otra guardia esta noche.|Beber agua también cuenta como cuidarse.|Ojalá hoy sea un turno tranquilo.",
            "¡Al refugio, sin empujar!|¡Apartaos de los infectados!|¡Nadie se queda atrás!",
            "¡No dejéis que os muerdan!|¡Necesito una salida despejada!|¡No os acerquéis a ese zombi!",
            "¿Hay alguien herido?|Primero atendemos a quien peor esté.|Respirad despacio; aquí podemos ayudaros.",
            "Amenaza controlada. Voy a revisar a los vecinos.|Gracias, has evitado muchas heridas.|Ahora toca cuidar de los que quedan.",
            "Mis manos saben curar; úsalas bien.|Esto sí que no estaba en el diagnóstico.|Vale, pero nada de correr hacia el peligro.",
            "Voy a buscar mi botiquín.|Volveré a pasar consulta.|Me alegra ver esta calle tranquila."
        },
        new[] {
            "Ese motor pide una revisión.|Con una buena llave arreglo casi todo.|Algún día acabaré mi furgoneta.",
            "¡Al taller no, que no tiene salida!|¡Vaya avería de día!|¡Soltad las herramientas y corred!",
            "¡Este problema no se arregla a martillazos!|¡Le falta un tornillo y le sobran dientes!|¡Necesito una puerta resistente!",
            "Puedo reforzar esa entrada.|Buscad algo para bloquear la puerta.|Aquí aguantamos; las bisagras están bien.",
            "Buen trabajo. Ni mi mejor reparación supera esto.|¡Ya podemos levantar la persiana!|Problema resuelto, por una vez sin recambios.",
            "Suave con las rodillas, que no tienen repuesto.|¿Ahora llevo piloto automático?|Tú conduce, pero sin abolladuras.",
            "Voy a recoger mis herramientas.|A ver si el taller sigue entero.|Tengo una persiana que reparar."
        },
        new[] {
            "Ese examen no se va a estudiar solo.|Necesito vacaciones de las vacaciones.|Hoy sí devuelvo el libro, lo prometo.",
            "¡Esto no entraba en el temario!|¡Dejo la mochila, pesa demasiado!|¡Ojalá sea un simulacro!",
            "¡No pienso repetir curso por un zombi!|¡Mi récord de velocidad empieza ahora!|¡Que alguien me diga que hay otra salida!",
            "Aquí hay cobertura, voy a avisar.|¿Puedo sentarme un segundo?|Voy a escribir que estamos a salvo.",
            "¡Te has ganado matrícula de honor!|¡Por fin una buena noticia!|Nunca me alegró tanto volver a estudiar.",
            "¿Esto cuenta como trabajo en grupo?|¡Eh, que yo iba por el otro lado!|Como suspendamos, la culpa es tuya.",
            "Voy a recuperar mi mochila.|Prometo no quejarme de clase mañana.|Qué ganas de un día aburrido."
        },
        new[] {
            "Conozco esta calle desde que era de tierra.|Antes nos saludábamos todos al pasar.|Un paseo corto y vuelvo a casa.",
            "¡Avisad a los vecinos de la esquina!|¡Por aquí, conozco un sitio seguro!|¡Otra vez esos bichos por mi barrio!",
            "¡A mi edad y todavía haciendo carreras!|¡Dejad pasar, que llevo prisa!|¡Ese no viene a pedir azúcar!",
            "Pasad al fondo, hay sitio para todos.|He visto días malos; saldremos de este.|No os separéis de vuestra gente.",
            "Has cuidado bien de nuestro barrio.|Me has quitado un peso de encima.|Hoy te has ganado un sitio en nuestra mesa.",
            "Despacio, que estas rodillas tienen historia.|¡A mí se me avisa antes de llevarme!|Te enseño el camino, pero sin prisas.",
            "Voy a ver cómo están mis vecinos.|Mi sillón me estará echando de menos.|Esta calle aún tiene mucha vida."
        },
        new[] {
            "Me quedan tres entregas en esta zona.|¿Alguien ha visto el número doce?|Conozco todos los atajos del barrio.",
            "¡Se suspenden las entregas!|¡Esto sí que es un retraso justificado!|¡Por esa calle no, está llena de zombis!",
            "¡Hoy el paquete soy yo!|¡Me sé un atajo, seguidme!|¡Ese corre más que mi bicicleta!",
            "He contado a los que venían conmigo.|Aquí puedo avisar al resto de repartidores.|Dejad libre la salida, por si acaso.",
            "¡Entrega completada: barrio a salvo!|Te debo una; no llegaba a la siguiente esquina.|Voy a marcar esto como incidencia resuelta.",
            "¡Eh, mi ruta iba en otra dirección!|Si corres, por lo menos lleva el paquete.|¿Servicio de navegación nuevo?",
            "Voy a terminar mi ruta.|Aún tengo un paquete en mi calle.|Espero que alguien siga esperando la entrega."
        }
    };

    private static readonly string[] Comunes =
    {
        "Qué bien sienta un poco de aire.|Hoy el barrio está tranquilo.|¿Nos conocemos de esta zona?|Voy a dar una vuelta más.|Espero encontrar a mis amigos.|Qué ganas de llegar a casa.|Voy a cruzar por la siguiente calle.|Parece que va a hacer buen día.",
        "¡Han llegado los zombis!|¡Todos al refugio!|¡No os quedéis en la calle!|¡Vienen por ahí, corred!|¡Buscad una salida!|¡Avisad a los demás!|¡Cuidado en el cruce!|¡Moveos, no hay tiempo!",
        "¡Lo tengo demasiado cerca!|¡Ayuda, por aquí!|¡Apartaos de su camino!|¡No miréis atrás!|¡Tengo que salir de aquí!|¡Corred hacia la otra calle!|¡No me dejéis atrás!|¡Está justo detrás!",
        "Aquí estaremos más seguros.|¿Estamos todos?|Quedaos lejos de la entrada.|Voy a recuperar el aliento.|Gracias por esperar.|Escuchad, ¿siguen fuera?|Vamos a mantener la calma.|Ojalá los demás lleguen pronto.",
        "¡Ya no quedan zombis!|¡Lo hemos conseguido!|Gracias por protegernos.|Podemos volver a nuestras calles.|Por fin ha terminado.|Pensé que no salíamos de esta.|¡Estamos a salvo!|Qué alivio volver a oír silencio.",
        "¡Eh! ¿Qué me está pasando?|Mis pies se mueven solos.|Espero que sepas adónde vamos.|¡Ten cuidado conmigo!|Esto es muy raro.|¿Ahora tú decides el camino?|Vamos, pero sin meternos en líos.|Avísame cuando pueda volver a lo mío.",
        "De vuelta a mi rincón del barrio.|Voy a comprobar que todo sigue bien.|Por fin, mi calle de siempre.|Toca retomar el día.|Me alegra volver a casa.|Espero encontrar a los vecinos.|Esta zona me resulta familiar.|Aquí es donde quería estar."
    };
    private static readonly string[] Nombres = { "Alex", "Cris", "Dani", "Fran", "Noa", "Sam", "Ari", "Pau", "Andrea", "Mar", "Robin", "Charlie" };
    private static readonly string[] Oficios = { "panadería", "sanidad", "taller", "estudiante", "vecindario", "reparto" };
    private readonly Dictionary<Evento, List<int>> bolsas = new();
    private readonly Dictionary<Evento, int> ultimas = new();
    private readonly float[] proximosEventos = new float[7];
    private TextMeshProUGUI texto;
    private Canvas lienzo;
    private RectTransform bocadillo;
    private Camera camara;
    private int personalidad;
    private string nombre;
    private float caduca;
    private float siguienteCharla;
    private float programadoPara;
    private float pendienteHasta;
    private int prioridadActual = -1;
    private Evento? pendiente;
    private bool visible;
    private bool tranquilo = true;

    internal void Inicializar(int identidad)
    {
        personalidad = identidad % Personajes.Length;
        nombre = Nombres[identidad % Nombres.Length] + " " + (identidad / Nombres.Length + 1);
        gameObject.name = nombre + " · " + Oficios[personalidad];
        siguienteCharla = Time.time + Random.Range(1f, 4f);
    }

    internal void Presencia(bool mostrar)
    {
        visible = mostrar;
        if (mostrar)
            siguienteCharla = Time.time + Random.Range(1f, 3f);
        if (!mostrar)
        {
            pendiente = null;
            if (lienzo != null)
                lienzo.gameObject.SetActive(false);
            caduca = 0f;
            prioridadActual = -1;
        }
    }

    internal void Reaccionar(Evento evento)
    {
        if (evento == Evento.Llegada) tranquilo = false;
        if (evento == Evento.Fin || evento == Evento.Regreso) tranquilo = true;
        if (!visible || Time.time < proximosEventos[(int)evento])
            return;
        int prioridad = Prioridad(evento);
        if ((pendiente.HasValue && Prioridad(pendiente.Value) > prioridad) ||
            (Time.time < caduca && prioridadActual > prioridad))
            return;
        proximosEventos[(int)evento] = Time.time + (evento == Evento.Peligro ? 14f : 7f);
        pendiente = evento;
        programadoPara = Time.time + Random.Range(0.15f, evento == Evento.Peligro ? 0.6f : 1.8f);
        pendienteHasta = Time.time + 12f;
    }

    private static int Prioridad(Evento evento) => evento == Evento.Paseo ? 0
        : evento == Evento.Regreso || evento == Evento.Refugio ? 1 : 2;

    private string ElegirFrase(Evento evento)
    {
        string[] propias = Personajes[personalidad][(int)evento].Split('|');
        string[] comunes = Comunes[(int)evento].Split('|');
        // Bolsas independientes: agota las frases antes de volver a mezclarlas.
        if (!bolsas.TryGetValue(evento, out List<int> bolsa))
            bolsas[evento] = bolsa = new List<int>();
        if (bolsa.Count == 0)
        {
            for (int i = 0; i < propias.Length + comunes.Length; i++) bolsa.Add(i);
            for (int i = bolsa.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (bolsa[i], bolsa[j]) = (bolsa[j], bolsa[i]);
            }
            if (ultimas.TryGetValue(evento, out int ultima) && bolsa[bolsa.Count - 1] == ultima)
                (bolsa[0], bolsa[bolsa.Count - 1]) = (bolsa[bolsa.Count - 1], bolsa[0]);
        }
        int indice = bolsa[bolsa.Count - 1];
        bolsa.RemoveAt(bolsa.Count - 1);
        ultimas[evento] = indice;
        return indice < propias.Length ? propias[indice] : comunes[indice - propias.Length];
    }

    private void LateUpdate()
    {
        if (!visible) return;
        if (camara == null) camara = Camera.main;
        bool cerca = camara != null && (camara.transform.position - transform.position).sqrMagnitude < 2025f;
        Vector3 pantalla = camara != null ? camara.WorldToScreenPoint(transform.position + Vector3.up * 2.2f) : Vector3.zero;
        bool enPantalla = cerca && pantalla.z > 0f && pantalla.x > 0f && pantalla.x < Screen.width &&
            pantalla.y > 0f && pantalla.y < Screen.height;
        if (tranquilo && !pendiente.HasValue && Time.time >= caduca && Time.time >= siguienteCharla && enPantalla)
        {
            siguienteCharla = Time.time + Random.Range(9f, 18f);
            if (cerca) Reaccionar(Evento.Paseo);
        }
        if (pendiente.HasValue && Time.time > pendienteHasta)
            pendiente = null;
        if (pendiente.HasValue && Time.time >= programadoPara && enPantalla)
        {
            Evento evento = pendiente.Value;
            pendiente = null;
            if (enPantalla)
            {
                if (texto == null)
                {
                    var interfaz = new GameObject("Diálogo de " + nombre, typeof(Canvas), typeof(CanvasScaler));
                    lienzo = interfaz.GetComponent<Canvas>();
                    lienzo.renderMode = RenderMode.ScreenSpaceOverlay;
                    lienzo.sortingOrder = 20;
                    var escalador = interfaz.GetComponent<CanvasScaler>();
                    escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    escalador.referenceResolution = new Vector2(1920f, 1080f);
                    escalador.matchWidthOrHeight = 0.5f;
                    var fondo = new GameObject("Bocadillo", typeof(RectTransform), typeof(Image));
                    fondo.transform.SetParent(interfaz.transform, false);
                    bocadillo = fondo.GetComponent<RectTransform>();
                    bocadillo.sizeDelta = new Vector2(340f, 112f);
                    bocadillo.pivot = new Vector2(0.5f, 0f);
                    var imagen = fondo.GetComponent<Image>();
                    imagen.color = new Color(0.035f, 0.045f, 0.06f, 0.92f);
                    imagen.raycastTarget = false;
                    var objeto = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
                    objeto.transform.SetParent(fondo.transform, false);
                    texto = objeto.GetComponent<TextMeshProUGUI>();
                    texto.rectTransform.anchorMin = Vector2.zero;
                    texto.rectTransform.anchorMax = Vector2.one;
                    texto.rectTransform.offsetMin = new Vector2(12f, 8f);
                    texto.rectTransform.offsetMax = new Vector2(-12f, -8f);
                    texto.font = TMP_Settings.defaultFontAsset;
                    texto.fontSize = 23f;
                    texto.enableAutoSizing = true;
                    texto.fontSizeMin = 18f;
                    texto.fontSizeMax = 23f;
                    texto.raycastTarget = false;
                    texto.alignment = TextAlignmentOptions.Center;
                    texto.color = Color.white;
                }
                texto.text = "<color=#FFD982>" + nombre + "</color>\n" + ElegirFrase(evento);
                caduca = Time.time + 6f;
                prioridadActual = Prioridad(evento);
            }
        }
        if (texto == null) return;
        lienzo.gameObject.SetActive(enPantalla && Time.time < caduca);
        if (!lienzo.gameObject.activeSelf) return;
        RectTransform raiz = (RectTransform)lienzo.transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(raiz, pantalla, null, out Vector2 punto);
        punto.x = Mathf.Clamp(punto.x, raiz.rect.xMin + 175f, raiz.rect.xMax - 175f);
        punto.y = Mathf.Clamp(punto.y + 12f, raiz.rect.yMin + 8f, raiz.rect.yMax - 120f);
        bocadillo.anchoredPosition = punto;
    }

    private void OnDisable()
    {
        if (lienzo != null) lienzo.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (lienzo != null) Destroy(lienzo.gameObject);
    }
}
