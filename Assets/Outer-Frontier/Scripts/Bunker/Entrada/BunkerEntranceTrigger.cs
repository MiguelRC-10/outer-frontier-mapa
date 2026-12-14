using System.Collections;
using UnityEngine;

/// <summary>
/// Entrada do Bunker Sul. Coloque num objeto com um BoxCollider (Is Trigger) na entrada do bunker.
///
/// - Só fica disponível enquanto a missão "Mapeando o Território" (missao_1_3) está ativa
///   e o diálogo ainda não foi visto.
/// - Dentro do trigger aparece o prompt de interação (apertar E).
/// - Ao interagir: o jogador perde o controle, toca o "Diálogo 2 – Descoberta do bunker"
///   (walkie-talkie com o adulto, 8 caixas), e no fim registra o evento "bunker_entrada_encontrada".
///   Isso conclui o objetivo da entrada do bunker; com as estações visitadas a missão fecha
///   e a próxima, "Ferramenta Improvisada" (fabricar o pé de cabra), começa.
///
/// O diálogo usa a mesma interface do crafting (SimpleDialogueUI: retrato do Adulto, pincelada, "Adulto" e balão de fala).
/// Se a cena não tiver um SimpleDialogueUI, o script cria um sozinho.
/// </summary>
[RequireComponent(typeof(Collider))]
public class BunkerEntranceTrigger : MonoBehaviour, IInteractable
{
    [Header("Missão")]
    [Tooltip("O diálogo só fica disponível enquanto esta missão estiver ativa.")]
    public string requiredQuestId = "missao_1_3";
    [Tooltip("Evento registrado no fim do diálogo (conclui o objetivo 'Encontrar a entrada do Bunker').")]
    public string completionEventId = "bunker_entrada_encontrada";

    [Header("Interação")]
    public string interactionLabel = "Examinar a entrada";

    [Header("Diálogo (mesma UI do crafting)")]
    [Tooltip("Opcional. Vazio = procura um SimpleDialogueUI na cena; se não houver, cria um.")]
    public SimpleDialogueUI dialogueUI;

    // Diálogo 2 – Descoberta do bunker (texto do documento).
    private static readonly string[] Lines =
    {
        "Ksshh... Alô? Estou na escuta! Está me ouvindo, garoto?",
        "...Espera, você está me dizendo que encontrou o quê?",
        "Ha-ha! Isso é incrível! Você chegou à entrada do bunker.",
        "Pelas plantas antigas da colônia, essa escotilha externa não tem tranca eletrônica. Ela é bem menos reforçada que o resto da base.",
        "Se a gente conseguir fazer alavanca na dobradiça, dá para forçar a abertura com um bom pé de cabra.",
        "Para forjar um aqui na bancada, vou precisar que você recolha ferro e zinco pelos arredores.",
        "Assim que reunir esses materiais, volte para a cabana. Eu monto a ferramenta para você.",
        "Tenha cuidado, garoto, estamos quase conseguindo."
    };

    private bool playerInside;
    private bool registeredInUI;
    private bool playing;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    // ---------------------------------------------------------
    // IInteractable
    // ---------------------------------------------------------

    public Transform GetInteractionTransform() => transform;
    public string GetInteractionName() => interactionLabel;
    public float GetCooldownProgress() => 1f;

    public void Interact()
    {
        if (playing || !playerInside || !IsAvailable()) return;
        StartCoroutine(PlayDialogue());
    }

    // ---------------------------------------------------------
    // Trigger / disponibilidade
    // ---------------------------------------------------------

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null) playerInside = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null) playerInside = false;
    }

    private bool IsAvailable()
    {
        QuestJournal journal = QuestManager.Journal;
        if (journal == null) return false;
        if (journal.HasEvent(completionEventId)) return false;

        QuestData active = journal.ActiveQuest;
        return active != null && active.questId == requiredQuestId;
    }

    private void Update()
    {
        // Registra/remove o prompt "E" conforme o jogador esteja na entrada e a missão esteja liberada.
        bool shouldRegister = playerInside && !playing && IsAvailable();
        if (shouldRegister == registeredInUI) return;

        if (InteractionUI.Instance == null) return;

        if (shouldRegister) InteractionUI.Instance.AddNearby(this);
        else InteractionUI.Instance.RemoveNearby(this);
        registeredInUI = shouldRegister;
    }

    private void OnDisable()
    {
        if (registeredInUI && InteractionUI.Instance != null) InteractionUI.Instance.RemoveNearby(this);
        registeredInUI = false;
        playerInside = false;

        if (playing)
        {
            playing = false;
            PlayerMovement.SetControlsLocked(false);
            if (dialogueUI != null) dialogueUI.Hide();
        }
    }

    // ---------------------------------------------------------
    // Diálogo
    // ---------------------------------------------------------

    private SimpleDialogueUI GetDialogueUI()
    {
        if (dialogueUI != null) return dialogueUI;

        dialogueUI = FindAnyObjectByType<SimpleDialogueUI>();
        if (dialogueUI != null) return dialogueUI;

        // A cena não tem a UI do crafting: cria uma (ela carrega o prefab e os sprites de Resources).
        GameObject go = new GameObject("BunkerDialogueUI");
        go.AddComponent<CraftingSceneView>();
        dialogueUI = go.AddComponent<SimpleDialogueUI>();
        return dialogueUI;
    }

    private IEnumerator PlayDialogue()
    {
        playing = true;

        if (InteractionUI.Instance != null)
        {
            InteractionUI.Instance.RemoveNearby(this);
            InteractionUI.Instance.HidePrompt();
        }
        registeredInUI = false;

        SimpleDialogueUI ui = GetDialogueUI();
        ui.Show(true);
        if (!SimpleDialogueUI.IsOpen)
        {
            Debug.LogError("[BunkerEntrance] Não foi possível abrir a UI de diálogo do crafting.", this);
            playing = false;
            yield break;
        }

        PlayerMovement.SetControlsLocked(true);
        yield return null; // o mesmo "E" que abriu o diálogo não pode já avançar a primeira fala

        for (int i = 0; i < Lines.Length; i++)
        {
            ui.SetText(Lines[i]);
            yield return null;

            // 1º toque completa a digitação, o seguinte avança (TryAdvance cuida disso).
            while (true)
            {
                if (!PauseManager.IsPaused && AdvancePressed() && ui.TryAdvance()) break;
                yield return null;
            }
        }

        ui.FadeOut();
        yield return new WaitForSecondsRealtime(ui.fadeDuration);
        ui.Hide();

        QuestData before = QuestManager.Journal.ActiveQuest;
        QuestManager.ReportEvent(completionEventId);
        QuestData after = QuestManager.Journal.ActiveQuest;

        PlayerMovement.SetControlsLocked(false);
        playing = false;

        // Se a missão do território fechou, avisa a nova missão (pé de cabra).
        if (after != null && after != before)
        {
            GameplayHUD hud = FindAnyObjectByType<GameplayHUD>();
            if (hud != null) hud.ShowCenterNotification("Nova missão: " + after.title);
        }
    }

    private static bool AdvancePressed()
    {
        return KeyBindings.GetDown(GameAction.Interact)
            || Input.GetKeyDown(KeyCode.Space)
            || Input.GetMouseButtonDown(0);
    }
}