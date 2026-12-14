#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cria (ou atualiza) as missões do PDF "Progressão de Missões" e coloca todas, em ordem, no QuestCatalog.
/// Menu: Tools > Quests > Criar missões da progressão (Ato I, II e III).
/// Pode ser rodado de novo sem duplicar: ele sobrescreve apenas os assets "Missao_*".
/// </summary>
public static class QuestProgressionBuilder
{
    private const string Dir = "Assets/Resources/Quests";
    private const string CatalogPath = "Assets/Resources/Quests/QuestCatalog.asset";
    private const string IntroPath = "Assets/Resources/Quests/Quest_FalarComAdulto.asset";
    private const string LeaveCabinPath = "Assets/Resources/Quests/Quest_SairDaCabana.asset";

    private const string Act1 = "Os Últimos Sobreviventes";
    private const string Act2 = "A busca por uma saída";
    private const string Act3 = "Sinal";

    private static QuestData.Objective Story(string id, string text, string eventId, bool trackBefore = false) =>
        new QuestData.Objective { id = id, description = text, type = QuestObjectiveType.StoryEvent, eventId = eventId, trackBeforeActivation = trackBefore };

    // Nome EXATO da cena do interior do bunker (a que carrega ao passar pela escotilha).
    private const string BunkerSceneName = "Bunker";

    private static QuestData.Objective Visit(string id, string text, string sceneName) =>
        new QuestData.Objective { id = id, description = text, type = QuestObjectiveType.VisitScene, sceneName = sceneName };

    private static QuestData.Objective Collect(string id, string text, ItemType item, int amount = 1) =>
        new QuestData.Objective { id = id, description = text, type = QuestObjectiveType.CollectItem, item = item, requiredAmount = amount };

    private static QuestData.Objective Craft(string id, string text, ItemType item, int amount = 1) =>
        new QuestData.Objective { id = id, description = text, type = QuestObjectiveType.CraftItem, item = item, requiredAmount = amount };

    [MenuItem("Tools/Quests/Criar missões da progressão (Ato I, II e III)")]
    public static void Build()
    {
        Directory.CreateDirectory(Dir);
        var list = new List<QuestData>();

        // Missão de introdução (conversar com o Adulto) já existente: continua sendo a primeira, agora dentro do Ato I.
        QuestData intro = AssetDatabase.LoadAssetAtPath<QuestData>(IntroPath);
        if (intro != null)
        {
            intro.actNumber = 1;
            intro.actTitle = Act1;
            EditorUtility.SetDirty(intro);
            list.Add(intro);
        }
        else Debug.LogWarning("[QUEST] " + IntroPath + " não encontrado. A progressão começa na Missão 1.1.");

        // Segunda missão do jogo: Sair da Cabana (já existente), também no Ato I.
        QuestData leaveCabin = AssetDatabase.LoadAssetAtPath<QuestData>(LeaveCabinPath);
        if (leaveCabin != null)
        {
            leaveCabin.actNumber = 1;
            leaveCabin.actTitle = Act1;
            EditorUtility.SetDirty(leaveCabin);
            list.Add(leaveCabin);
        }
        else Debug.LogWarning("[QUEST] " + LeaveCabinPath + " não encontrado. Ela não entrou no catálogo.");

        list.Add(Make("Missao_1_1_LuzContraSombras", "missao_1_1", "Luz Contra as Sombras", 1, Act1,
            "Antes de se afastar da cabana para explorar o planeta, o garoto precisa dominar o uso da lanterna, sua única defesa imediata contra a criatura que ronda a escuridão, gerenciando a energia com cuidado para não ficar vulnerável na floresta.",
            Story("ligar_lanterna", "Aperte F para ligar e desligar a lanterna", "flashlight:toggled")));

        list.Add(Make("Missao_1_2_SuprimentosParaResistir", "missao_1_2", "Suprimentos para Resistir", 1, Act1,
            "Com o adulto ferido e impossibilitado de sair, cabe ao garoto vasculhar a mata ao redor da cabana para garantir alimentos, água e recursos essenciais para manter os dois vivos.",
            Collect("coletar_fungos", "Coletar fungos", ItemType.FungoComum, 3)));

        // ---- Continuação da missão 1.2: recipiente metálico, ferro, gelo, água potável e sopa ----
        // Evento enviado pelo CraftingNpc quando o jogador conversa com o adulto com esta missão ativa.
        list.Add(Make("Missao_1_2b_RecipienteMetalico", "missao_1_2b", "Craftar um recipiente metálico", 1, Act1,
            "Para ferver a sopa o garoto precisa de água potável, e para isso é preciso um recipiente metálico. Dica: falar com o adulto para mais informações.",
            Story("falar_adulto_recipiente", "Falar com o adulto sobre o recipiente metálico", "adulto:recipiente_explicado")));

        // Os objetivos abaixo usam os eventos "collect:" / "craft:" com trackBefore, assim não travam
        // caso o jogador já tenha pegado/craftado o item antes da missão aparecer.
        list.Add(Make("Missao_1_2c_FerroNaFloresta", "missao_1_2c", "Ferro na Floresta", 1, Act1,
            "O adulto explicou que o recipiente metálico precisa de ferro. Procure sucata e minério pela floresta.",
            Story("achar_ferro", "Achar ferro na floresta", "collect:" + ItemType.Ferro, true)));

        list.Add(Make("Missao_1_2d_GeloNaPraia", "missao_1_2d", "Gelo na Praia", 1, Act1,
            "Para ter água potável é preciso derreter gelo. O adulto disse que há gelo na praia.",
            Story("achar_gelo", "Achar gelo na praia", "collect:" + ItemType.Gelo, true)));

        list.Add(Make("Missao_1_2e_AguaPotavelESopa", "missao_1_2e", "Água Potável e Sopa", 1, Act1,
            "Com ferro e gelo em mãos, volte à cabana: fabrique o recipiente, purifique a água e prepare a sopa de cogumelo e entregue ao adulto (Dividir a comida).",
            Story("craftar_recipiente", "Craftar um recipiente metálico", "craft:" + ItemType.RecipienteMetalico, true),
            Story("craftar_agua", "Craftar água potável", "craft:" + ItemType.AguaPotavel, true),
            Story("entregar_sopa", "Entregar a sopa de cogumelo ao adulto", "adulto:sopa_entregue")));

        list.Add(Make("Missao_1_3_MapeandoOTerritorio", "missao_1_3", "Mapeando o Território", 2, Act2,
            "Seguindo as orientações do adulto, o garoto deve avançar mais fundo pela floresta para investigar as antigas estações de pesquisa da colônia e descobrir a localização do bunker onde podem estar as peças do comunicador.",
            Visit("estacao_pesquisa_1", "Localizar a 1ª estação de pesquisa abandonada", "EstacaoDePesquisa1"),
            Visit("estacao_pesquisa_2", "Localizar a 2ª estação de pesquisa abandonada", "EstacaoDePesquisa2"),
            Story("entrada_bunker", "Encontrar a entrada do Bunker", "bunker_entrada_encontrada")));

        list.Add(Make("Missao_1_4_FerramentaImprovisada", "missao_1_4", "Ferramenta Improvisada", 2, Act2,
            "Com os materiais recolhidos na floresta e nas estações, o garoto conta com a orientação técnica do adulto na bancada da cabana para transformar seus materiais em ferramentas indispensáveis para explorar áreas bloqueadas.",
            Collect("coletar_ferro", "Coletar 1 ferro", ItemType.Ferro, 1),
            Collect("coletar_zinco", "Coletar 1 zinco", ItemType.Zinco, 1),
            Craft("fabricar_pe_de_cabra", "Fabricar o Pé de Cabra", ItemType.PeDeCabra, 1)));

        list.Add(Make("Missao_1_5_EntrarNoBunker", "missao_1_5", "Entrar no Bunker", 2, Act2,
            "Com o pé de cabra em mãos, o garoto volta à entrada do bunker, força a escotilha e entra na instalação em busca das peças do comunicador.",
            Visit("entrar_bunker", "Entrar no bunker", BunkerSceneName)));

        // ---------------- ATO III: Sinal ----------------
        // Os objetivos de história dependem de eventos (QuestEventRelay / QuestManager.ReportEvent).
        // Os que podem ser feitos fora de ordem aceitam descobertas anteriores (trackBefore = true).
        list.Add(Make("Missao_3_1_UltimosPreparativos", "missao_3_1", "Últimos Preparativos", 3, Act3,
            "Ao entrar no bunker, o garoto encontra a Sala do Painel Geral. Ela parece estar trancada e inacessível: é preciso encontrar uma forma de entrar na sala.",
            Story("entrar_sala_painel", "Encontrar uma forma de entrar na Sala do Painel Geral", "painel_geral_porta_aberta", true)));

        list.Add(Make("Missao_3_2_RumoAsProfundezas", "missao_3_2", "Rumo às Profundezas", 3, Act3,
            "No interior do bunker, o garoto utiliza o módulo de energia recuperado para destravar a comporta principal do corredor e acessar o nível mais profundo da instalação.",
            Story("inserir_modulo_energia", "Inserir o Módulo de Energia no painel da comporta bloqueada", "comporta_modulo_inserido", true)));

        list.Add(Make("Missao_3_3_CacadaNaCamaraDeBritagem", "missao_3_3", "Caçada na Câmara de Britagem", 3, Act3,
            "Ao encontrar o manual de operação na Sala de Reuniões, o garoto descobre como reativar a prensa industrial e decide usar o sistema para eliminar a criatura de uma vez por todas.",
            Story("valvula_limpeza", "Instalar a 1ª válvula (Sala de Limpeza) na Sala de Encanamento", "valvula_limpeza_instalada", true),
            Story("valvula_armazenagem", "Instalar a 2ª válvula (Sala de Armazenagem 2) na Sala de Encanamento", "valvula_armazenagem_instalada", true),
            Story("restaurar_energia_britadora", "Ir até a Sala da Elétrica e restaurar a energia da britadora", "britadora_energia_restaurada", true),
            Story("emissor_de_som", "Coletar o Emissor de Som no Laboratório", "emissor_som_coletado", true),
            Story("prender_criatura", "Prender a criatura na britadora e acioná-la", "criatura_presa_britadora"),
            Story("matar_criatura", "Matar a criatura", "criatura_eliminada")));

        list.Add(Make("Missao_Principal_SinalParaCasa", "missao_principal_sinal", "O Sinal para Casa", 0, "",
            "Para escapar do planeta e enviar um pedido de socorro, o garoto precisa concluir o comunicador que vem sendo construído ao longo dos anos. Para isso, deve vasculhar a região atrás das peças restantes.",
            Collect("componentes", "Encontrar Componentes pela região", ItemType.Componentes, 4)));

        // Última missão: ao fabricar o Comunicador toca o Painel Final e o jogo volta ao menu (ver CraftingNpc).
        list.Add(Make("Missao_Final_Comunicador", "missao_final_comunicador", "Construir o Comunicador", 0, "",
            "Com os componentes em mãos, o garoto volta à cabana para, junto do adulto, fabricar o comunicador e enviar o pedido de socorro.",
            Craft("fabricar_comunicador", "Voltar para o adulto e fabricar o comunicador", ItemType.Comunicador, 1)));

        QuestCatalog catalog = AssetDatabase.LoadAssetAtPath<QuestCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<QuestCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        foreach (QuestData old in catalog.quests)
            if (old != null && !list.Contains(old))
                Debug.Log("[QUEST] Fora do catálogo (o asset continua na pasta): " + old.name);

        catalog.quests = list;
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[QUEST] Catálogo atualizado com " + list.Count + " missões, em ordem.");
    }

    private static QuestData Make(string fileName, string id, string title, int act, string actTitle, string description, params QuestData.Objective[] objectives)
    {
        string path = Dir + "/" + fileName + ".asset";
        QuestData quest = AssetDatabase.LoadAssetAtPath<QuestData>(path);
        if (quest == null)
        {
            quest = ScriptableObject.CreateInstance<QuestData>();
            AssetDatabase.CreateAsset(quest, path);
        }
        quest.questId = id;
        quest.title = title;
        quest.actNumber = act;
        quest.actTitle = actTitle;
        quest.description = description;
        quest.objectives = new List<QuestData.Objective>(objectives);
        EditorUtility.SetDirty(quest);
        return quest;
    }
}
#endif