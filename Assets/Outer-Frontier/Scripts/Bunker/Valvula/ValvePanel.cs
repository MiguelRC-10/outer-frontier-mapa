using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Painel hidráulico da Sala de Encanamento: o jogador equipa uma Válvula (ItemType.valvula) na hotbar,
/// segura o botão de usar perto do painel e instala UMA válvula por vez (2 no total).
/// Cada instalação envia o evento de quest do encaixe (ex.: "valvula_limpeza_instalada").
/// O progresso é salvo junto com o save do jogo (usa SaveManager.MarkCollected).
/// Requer um Collider com "Is Trigger" marcado, cobrindo a área onde o jogador deve ficar para interagir.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ValvePanel : MonoBehaviour
{
    [System.Serializable]
    public class ValveSocket
    {
        [Tooltip("Modelo da válvula já encaixada no painel. Fica escondido até a instalação.")]
        public GameObject installedVisual;
        [Tooltip("Evento de quest enviado ao instalar este encaixe. Deve bater com o StoryEvent da missão.")]
        public string questEventId;
    }

    [Header("Persistência")]
    [Tooltip("ID único deste painel. Deixe vazio para gerar automático pela cena, nome e posição.")]
    public string panelID;

    [Header("Encaixes das Válvulas")]
    public ValveSocket[] sockets = new ValveSocket[]
    {
        new ValveSocket { questEventId = "valvula_limpeza_instalada" },
        new ValveSocket { questEventId = "valvula_armazenagem_instalada" }
    };

    [Min(0.2f)] public float holdDuration = 1.5f;

    [Header("Porta a Destrancar")]
    [Tooltip("Objetos desativados quando todas as válvulas forem instaladas (porta, grade, bloqueio...). " +
             "Também são desativados ao recarregar a cena se as válvulas já estavam instaladas.")]
    public GameObject[] doorsToUnlock;

    [Header("Textos na Tela")]
    public string missingItemText = "Equipe uma Válvula na Hotbar";
    [Tooltip("{atual} e {total} são trocados pelo número da válvula e pelo total de encaixes.")]
    public string readyPrompt = "Segure [Botão Direito] para instalar a Válvula ({atual}/{total})";
    public string progressText = "Instalando Válvula...";

    [Header("Eventos (Opcional)")]
    [Tooltip("Chamado toda vez que uma válvula é instalada.")]
    public UnityEvent onValveInstalled;
    [Tooltip("Chamado quando a última válvula é instalada. Também é chamado ao recarregar a cena se todas já estavam instaladas, " +
             "então use para ligar estados (vapor, britadora, portas) e não para falas ou sons únicos.")]
    public UnityEvent onAllValvesInstalled;

    public int InstalledCount => installedCount;
    public bool AllInstalled => sockets != null && installedCount >= sockets.Length;

    private HotbarController hotbar;
    private PlayerInventory inventory;
    private Transform playerRoot;

    private int installedCount;
    private float holdTimer;
    private bool isPlayerInRange;
    private bool mustReleaseButton;

    private string SocketKey(int index)
    {
        string baseId = string.IsNullOrWhiteSpace(panelID) ? SaveManager.WorldId(gameObject) : panelID.Trim();
        return "valvepanel|" + baseId + "|" + index;
    }

    private void Start()
    {
        hotbar = FindFirstObjectByType<HotbarController>();
        if (hotbar != null)
        {
            playerRoot = hotbar.transform.root;
            inventory = hotbar.inventory != null ? hotbar.inventory : hotbar.GetComponentInParent<PlayerInventory>();
        }
        else
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerRoot = player.transform.root;
                inventory = player.GetComponentInParent<PlayerInventory>();
            }
        }

        // Restaura o que já foi instalado (save carregado ou volta à cena)
        installedCount = 0;
        for (int i = 0; i < sockets.Length; i++)
        {
            bool installed = SaveManager.IsCollected(SocketKey(i));
            if (installed) installedCount++;
            SetSocketVisual(i, installed);
        }

        if (AllInstalled)
        {
            UnlockDoors();
            onAllValvesInstalled?.Invoke();
        }
    }

    private void UnlockDoors()
    {
        if (doorsToUnlock == null) return;
        foreach (GameObject door in doorsToUnlock)
        {
            if (door != null) door.SetActive(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayerCollider(other))
            isPlayerInRange = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayerCollider(other))
        {
            isPlayerInRange = false;
            holdTimer = 0f;
            HidePrompt();
        }
    }

    private void OnDisable()
    {
        HidePrompt();
    }

    private bool IsPlayerCollider(Collider other)
    {
        if (other == null) return false;
        if (other.CompareTag("Player")) return true;
        if (playerRoot != null && (other.transform == playerRoot || other.transform.IsChildOf(playerRoot)))
            return true;
        return other.GetComponentInParent<HotbarController>() != null;
    }

    private void Update()
    {
        if (AllInstalled) return;

        if (!isPlayerInRange || IsAnyMenuOpen())
        {
            holdTimer = 0f;
            HidePrompt();
            return;
        }

        if (!IsValveSelected())
        {
            holdTimer = 0f;
            if (CrowbarPromptUI.Instance != null)
                CrowbarPromptUI.Instance.Show(this, CrowbarPromptUI.PromptState.MissingItem, missingItemText);
            return;
        }

        bool held = KeyBindings.GetHeld(GameAction.HotbarUse);

        // Depois de instalar uma válvula, o jogador precisa soltar o botão antes de instalar a próxima
        if (mustReleaseButton)
        {
            if (!held) mustReleaseButton = false;
            held = false;
        }

        if (held)
        {
            holdTimer += Time.deltaTime;
            if (holdTimer >= holdDuration)
            {
                InstallValve();
                return;
            }
        }
        else if (holdTimer > 0f)
        {
            holdTimer = 0f;
        }

        if (CrowbarPromptUI.Instance != null)
        {
            if (holdTimer > 0f)
                CrowbarPromptUI.Instance.Show(this, CrowbarPromptUI.PromptState.InProgress, progressText, holdTimer / holdDuration);
            else
                CrowbarPromptUI.Instance.Show(this, CrowbarPromptUI.PromptState.Ready, BuildReadyPrompt());
        }
    }

    private string BuildReadyPrompt()
    {
        return readyPrompt
            .Replace("{atual}", (installedCount + 1).ToString())
            .Replace("{total}", sockets.Length.ToString());
    }

    private void InstallValve()
    {
        holdTimer = 0f;
        if (!ConsumeSelectedValve()) return;

        int index = installedCount;
        installedCount++;
        mustReleaseButton = true;

        SaveManager.MarkCollected(SocketKey(index));
        SetSocketVisual(index, true);
        HidePrompt();

        string questEvent = sockets[index].questEventId;
        if (!string.IsNullOrWhiteSpace(questEvent))
            QuestManager.ReportEvent(questEvent.Trim());

        onValveInstalled?.Invoke();

        if (AllInstalled)
        {
            isPlayerInRange = false;
            UnlockDoors();
            onAllValvesInstalled?.Invoke();
        }
    }

    private bool ConsumeSelectedValve()
    {
        if (hotbar == null || inventory == null) return false;

        for (int i = 0; i < hotbar.slots.Count; i++)
        {
            if (inventory.GetEquippedItem(i) == ItemType.valvula)
                return inventory.TryConsumeEquippedItem(i);
        }
        return false;
    }

    private bool IsValveSelected()
    {
        return hotbar != null && hotbar.SelectedItem == ItemType.valvula;
    }

    private void SetSocketVisual(int index, bool visible)
    {
        if (sockets == null || index < 0 || index >= sockets.Length) return;
        if (sockets[index] != null && sockets[index].installedVisual != null)
            sockets[index].installedVisual.SetActive(visible);
    }

    private void HidePrompt()
    {
        if (CrowbarPromptUI.Instance != null)
            CrowbarPromptUI.Instance.Hide(this);
    }

    private static bool IsAnyMenuOpen()
    {
        return GameOverManager.IsGameOver ||
               PauseManager.IsPaused ||
               InventoryUI.IsOpen ||
               CraftingNpc.IsMenuOpen ||
               StorageChest.IsChestOpen;
    }
}
