using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Cutscene de abertura do Novo Jogo: 4 painéis ilustrados, cada um com 3 caixas de texto.
///
/// Monta toda a interface por código (nenhuma cena/prefab precisa ser editado) e fica em
/// DontDestroyOnLoad, para continuar preto por cima da transição de cena e só então clarear.
///
/// Controles: ESPAÇO / ENTER / clique = completa a frase e depois avança. ESC = pula a cutscene.
///
/// As imagens são carregadas de Resources/Cutscenes/intro_painel_1..4.
/// </summary>
public class IntroCutscenePlayer : MonoBehaviour
{
    private class PanelData
    {
        public string image;
        public string[] boxes;
        public PanelData(string image, params string[] boxes) { this.image = image; this.boxes = boxes; }
    }

    // Texto exatamente como no documento "Diálogos das cutscenes".
    private static readonly PanelData[] IntroPanels =
    {
        new PanelData("intro_painel_1",
            "O bunker era o único mundo que eu conhecia. Lá dentro, as luzes nunca se apagavam e sempre havia vozes nos corredores.",
            "Meus pais diziam que estávamos construindo um lar seguro, mesmo com a floresta escura do lado de fora.",
            "Enquanto estivéssemos todos juntos, parecia que nada podia nos alcançar."),

        new PanelData("intro_painel_2",
            "Até a noite em que os alarmes tocaram e o metal das portas começou a ranger como papel.",
            "Uma sombra enorme invadiu os corredores. As lanternas falharam, e o som dos gritos tomou conta de tudo.",
            "Meus pais me empurraram para longe e mandaram eu correr sem olhar para trás..."),

        new PanelData("intro_painel_3",
            "Só o velho conseguiu me alcançar no meio do caos. Ele segurou a minha mão e me puxou para fora na escuridão da floresta.",
            "Aquela coisa nos perseguiu entre as árvores, mas ele usou a própria lanterna para cegar a criatura e me proteger.",
            "Mesmo ferido e sangrando, ele não soltou a minha mão até chegarmos longe o bastante."),

        new PanelData("intro_painel_4",
            "Encontramos abrigo nesta velha cabana, longe das ruínas da colônia.",
            "Ninguém mais conseguiu escapar. Agora, o silêncio da floresta é tudo o que sobrou.",
            "Ele está machucado demais para sair... e nossa única chance de sobreviver está nas peças desse comunicador."),
    };

    // Painel Final: O Sinal de Esperança
    private static readonly PanelData[] EndingPanels =
    {
        new PanelData("final_painel",
            "Depois do estrondo no fundo do bunker, o silêncio finalmente voltou para a floresta. Aquela criatura não vai mais machucar ninguém.",
            "Com as últimas peças no lugar, o velho ligou o comunicador, e pela primeira vez em anos uma luz verde acendeu na bancada.",
            "O sinal estava sendo enviado para além das nuvens... e o medo que me acompanhava no escuro começou a desaparecer.",
            "Meus pais não puderam ver este momento, mas nós conseguimos. Agora, só precisamos esperar pelo resgate."),
    };

    private const string ResourcesFolder = "Cutscenes/";
    private static readonly Color BackgroundColor = new Color32(25, 25, 25, 255); // mesmo fundo das ilustrações

    [Header("Ritmo")]
    public float secondsPerCharacter = 0.035f;
    public float panelFadeDuration = 0.9f;
    public float textFadeDuration = 0.25f;
    [Tooltip("Zoom lento aplicado à ilustração (1 = sem zoom).")]
    public float slowZoomAmount = 1.06f;
    public float slowZoomSeconds = 30f;

    private Canvas canvas;
    private Image background;
    private CanvasGroup panelGroup;
    private RawImage art;
    private RectTransform panelRect;
    private float artAspect = 1.414f;
    private CanvasGroup textGroup;
    private TextMeshProUGUI storyText;
    private CanvasGroup hintGroup;
    private float zoomStartTime;
    private bool skipRequested;
    private PanelData[] panels = IntroPanels;
    private float holdAfterLastBox; // segundos mostrando só a ilustração depois da última fala

    public static IntroCutscenePlayer Create()
    {
        GameObject go = new GameObject("IntroCutscene");
        DontDestroyOnLoad(go);
        return go.AddComponent<IntroCutscenePlayer>();
    }

    /// <summary>Cria o player no modo "final do jogo" (Painel Final + volta ao menu). Use StartEnding().</summary>
    public static IntroCutscenePlayer CreateEnding()
    {
        IntroCutscenePlayer player = Create();
        player.panels = EndingPanels;
        player.holdAfterLastBox = 6f;
        return player;
    }

    private void Awake()
    {
        BuildUI();
    }

    /// <summary>Toca o Painel Final e volta para o menu principal.</summary>
    public void StartEnding()
    {
        StartCoroutine(EndingRoutine());
    }

    private IEnumerator EndingRoutine()
    {
        PlayerMovement.SetControlsLocked(true);
        yield return PlayRoutine();

        Time.timeScale = 1f;
        SceneManager.LoadScene(SaveManager.MenuSceneName);
        PlayerMovement.SetControlsLocked(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        FinishAfterSceneLoad();
    }

    // ---------------------------------------------------------
    // Sequência
    // ---------------------------------------------------------

    /// <summary>Toca a cutscene inteira. Ao terminar, a tela fica totalmente escura.</summary>
    public IEnumerator PlayRoutine()
    {
        panelGroup.alpha = 0f;
        yield return FadeImage(background, 0f, 1f, 0.4f);

        for (int p = 0; p < panels.Length && !skipRequested; p++)
        {
            PanelData panel = panels[p];
            ShowArt(panel.image);
            textGroup.alpha = 0f;
            storyText.text = string.Empty;
            hintGroup.alpha = 0f;

            yield return FadeGroup(panelGroup, 0f, 1f, panelFadeDuration);

            for (int b = 0; b < panel.boxes.Length && !skipRequested; b++)
                yield return ShowBox(panel.boxes[b]);

            // Final do jogo: deixa só a ilustração na tela por alguns segundos.
            if (!skipRequested && holdAfterLastBox > 0f && p == panels.Length - 1)
            {
                yield return FadeGroup(textGroup, textGroup.alpha, 0f, textFadeDuration);
                float held = 0f;
                while (held < holdAfterLastBox && !CheckSkip())
                {
                    held += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            yield return FadeGroup(panelGroup, panelGroup.alpha, 0f, skipRequested ? 0.25f : panelFadeDuration);
            yield return null;
        }

        panelGroup.alpha = 0f;
    }

    /// <summary>Chamar logo depois de SceneManager.LoadScene: clareia a tela e se destrói.</summary>
    public void FinishAfterSceneLoad()
    {
        StartCoroutine(FinishRoutine());
    }

    private IEnumerator FinishRoutine()
    {
        // Dá tempo da cena nova inicializar atrás do preto.
        yield return null;
        yield return null;
        yield return FadeImage(background, 1f, 0f, 0.8f);
        Destroy(gameObject);
    }

    private IEnumerator ShowBox(string text)
    {
        // Esconde o texto antigo, troca e mostra de novo.
        if (textGroup.alpha > 0f)
            yield return FadeGroup(textGroup, textGroup.alpha, 0f, textFadeDuration);

        hintGroup.alpha = 0f;
        storyText.text = text;
        storyText.maxVisibleCharacters = 0;
        textGroup.alpha = 1f;

        int total = text.Length;
        float elapsed = 0f;
        int shown = 0;

        while (shown < total)
        {
            if (CheckSkip()) yield break;
            if (AdvancePressed()) break; // completa a frase

            elapsed += Time.unscaledDeltaTime;
            shown = Mathf.Min(total, Mathf.FloorToInt(elapsed / Mathf.Max(0.001f, secondsPerCharacter)));
            storyText.maxVisibleCharacters = shown;
            yield return null;
        }

        storyText.maxVisibleCharacters = int.MaxValue;
        yield return null; // evita que o mesmo clique que completou a frase também avance

        // Espera o jogador continuar, com a dica pulsando.
        float pulse = 0f;
        while (!AdvancePressed())
        {
            if (CheckSkip()) yield break;
            pulse += Time.unscaledDeltaTime;
            hintGroup.alpha = 0.35f + 0.45f * (0.5f + 0.5f * Mathf.Sin(pulse * 3f));
            yield return null;
        }

        hintGroup.alpha = 0f;
    }

    private bool CheckSkip()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) skipRequested = true;
        return skipRequested;
    }

    private static bool AdvancePressed()
    {
        return Input.GetKeyDown(KeyCode.Space)
            || Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.KeypadEnter)
            || Input.GetMouseButtonDown(0);
    }

    // ---------------------------------------------------------
    // Imagem
    // ---------------------------------------------------------

    private Texture2D createdTexture; // textura criada por nós (StreamingAssets); precisa ser destruída

    private Texture2D LoadArt(string imageName)
    {
        if (createdTexture != null) { Destroy(createdTexture); createdTexture = null; }

        // 1) Resources/Cutscenes (importado pelo Unity)
        Texture2D tex = Resources.Load<Texture2D>(ResourcesFolder + imageName);
        if (tex == null)
        {
            Sprite sp = Resources.Load<Sprite>(ResourcesFolder + imageName);
            if (sp != null) tex = sp.texture;
        }
        if (tex != null)
        {
            Debug.Log($"[IntroCutscene] '{imageName}' carregada de Resources ({tex.width}x{tex.height}).");
            return tex;
        }

        // 2) StreamingAssets/Cutscenes/*.png (lido direto do arquivo, sem depender do importador)
        string path = System.IO.Path.Combine(Application.streamingAssetsPath, "Cutscenes", imageName + ".png");
        if (System.IO.File.Exists(path))
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (t.LoadImage(System.IO.File.ReadAllBytes(path)))
            {
                t.wrapMode = TextureWrapMode.Clamp;
                createdTexture = t;
                Debug.Log($"[IntroCutscene] '{imageName}' carregada de StreamingAssets ({t.width}x{t.height}).");
                return t;
            }
            Destroy(t);
        }

        Debug.LogError($"[IntroCutscene] Não achei a imagem '{imageName}' (Resources/{ResourcesFolder} nem {path}).");
        return null;
    }

    private void ShowArt(string imageName)
    {
        Texture2D tex = LoadArt(imageName);
        if (tex == null)
        {
            art.texture = null;
            art.color = Color.clear;
            return;
        }

        art.texture = tex;
        art.uvRect = new Rect(0f, 0f, 1f, 1f);
        art.color = Color.white;
        art.enabled = true;
        artAspect = (float)tex.width / tex.height;
        FitArt();
        art.rectTransform.localScale = Vector3.one;
        zoomStartTime = Time.unscaledTime;
    }

    private void Update()
    {
        if (art == null || panelGroup == null || panelGroup.alpha <= 0f) return;

        FitArt();
        float t = Mathf.Clamp01((Time.unscaledTime - zoomStartTime) / Mathf.Max(0.01f, slowZoomSeconds));
        float scale = Mathf.Lerp(1f, slowZoomAmount, t);
        art.rectTransform.localScale = new Vector3(scale, scale, 1f);
    }

    // Encaixa a ilustração inteira na tela (sem cortar), calculado à mão.
    private void FitArt()
    {
        if (art == null || panelRect == null) return;
        Rect r = panelRect.rect;
        if (r.width <= 1f || r.height <= 1f) return;

        float w = r.width, h = r.width / artAspect;
        if (h > r.height) { h = r.height; w = h * artAspect; }
        art.rectTransform.sizeDelta = new Vector2(w, h);
    }

    // ---------------------------------------------------------
    // Interface (montada por código)
    // ---------------------------------------------------------

    private void BuildUI()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // acima de qualquer menu/fade

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        // Fundo opaco: também impede cliques de chegarem ao menu.
        background = NewChild<Image>("Background", transform);
        background.color = new Color(BackgroundColor.r, BackgroundColor.g, BackgroundColor.b, 0f);
        background.raycastTarget = true;
        Stretch(background.rectTransform);

        // Tudo que aparece/some junto com o painel.
        GameObject panelRoot = new GameObject("Panel", typeof(RectTransform), typeof(CanvasGroup));
        panelRoot.transform.SetParent(transform, false);
        Stretch((RectTransform)panelRoot.transform);
        panelGroup = panelRoot.GetComponent<CanvasGroup>();
        panelRect = (RectTransform)panelRoot.transform;
        panelGroup.blocksRaycasts = false;

        // Ilustração (encaixa inteira na tela, sem cortar).
        art = NewChild<RawImage>("Art", panelRoot.transform);
        art.raycastTarget = false;
        RectTransform artRect = art.rectTransform;
        artRect.anchorMin = artRect.anchorMax = artRect.pivot = new Vector2(0.5f, 0.5f);
        artRect.anchoredPosition = Vector2.zero;
        artRect.sizeDelta = new Vector2(1920f, 1357f);

        // Degradê escuro embaixo para o texto ficar legível.
        Image band = NewChild<Image>("TextBand", panelRoot.transform);
        band.sprite = BuildGradientSprite();
        band.raycastTarget = false;
        RectTransform bandRect = band.rectTransform;
        bandRect.anchorMin = new Vector2(0f, 0f);
        bandRect.anchorMax = new Vector2(1f, 0f);
        bandRect.pivot = new Vector2(0.5f, 0f);
        bandRect.sizeDelta = new Vector2(0f, 380f);
        bandRect.anchoredPosition = Vector2.zero;

        // Texto da história.
        GameObject textRoot = new GameObject("StoryText", typeof(RectTransform), typeof(CanvasGroup));
        textRoot.transform.SetParent(panelRoot.transform, false);
        RectTransform textRect = (RectTransform)textRoot.transform;
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(1f, 0f);
        textRect.pivot = new Vector2(0.5f, 0f);
        textRect.offsetMin = new Vector2(220f, 80f);
        textRect.offsetMax = new Vector2(-220f, 300f);
        textGroup = textRoot.GetComponent<CanvasGroup>();
        textGroup.alpha = 0f;

        storyText = textRoot.AddComponent<TextMeshProUGUI>();
        storyText.font = LoadFont();
        storyText.fontSize = 44f;
        storyText.color = new Color(0.95f, 0.95f, 0.95f, 1f);
        storyText.alignment = TextAlignmentOptions.Center;
        storyText.raycastTarget = false;
        storyText.text = string.Empty;

        // Dicas de controle.
        TextMeshProUGUI hint = NewHint("Hint", panelRoot.transform, "ESPAÇO / CLIQUE para continuar",
            TextAlignmentOptions.BottomRight, new Vector2(1f, 0f), new Vector2(-60f, 36f));
        hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0f;

        NewHint("Skip", transform, "ESC  pular", TextAlignmentOptions.TopRight,
            new Vector2(1f, 1f), new Vector2(-60f, -36f)).color = new Color(1f, 1f, 1f, 0.35f);
    }

    private TextMeshProUGUI NewHint(string name, Transform parent, string text, TextAlignmentOptions align,
        Vector2 anchor, Vector2 position)
    {
        TextMeshProUGUI t = NewChild<TextMeshProUGUI>(name, parent);
        t.font = LoadFont();
        t.text = text;
        t.fontSize = 24f;
        t.color = new Color(1f, 1f, 1f, 0.8f);
        t.alignment = align;
        t.raycastTarget = false;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.sizeDelta = new Vector2(700f, 50f);
        r.anchoredPosition = position;
        return t;
    }

    private static TMP_FontAsset LoadFont()
    {
        // Mesma fonte já usada pelas telas do jogo; cai para a padrão do TMP se não existir.
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("UI/Quests/QuestFont");
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    private static Sprite BuildGradientSprite()
    {
        const int height = 64;
        Texture2D tex = new Texture2D(1, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < height; y++)
        {
            float t = y / (height - 1f);                 // 0 = base, 1 = topo da faixa
            float a = Mathf.SmoothStep(0.88f, 0f, t);
            tex.SetPixel(0, y, new Color(0.05f, 0.05f, 0.05f, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f));
    }

    private static T NewChild<T>(string name, Transform parent) where T : Component
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.AddComponent<T>();
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    // ---------------------------------------------------------
    // Fades (sempre em tempo não escalonado)
    // ---------------------------------------------------------

    private static IEnumerator FadeGroup(CanvasGroup group, float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        group.alpha = to;
    }

    private static IEnumerator FadeImage(Image image, float from, float to, float duration)
    {
        Color c = image.color;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            c.a = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            image.color = c;
            yield return null;
        }
        c.a = to;
        image.color = c;
    }
}
