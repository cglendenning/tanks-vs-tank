using TreadShred.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class TreadShredProgress : MonoBehaviour
{
    internal const string TierKey = "TreadShredTier";
    internal const string PromotionKey = "TreadShredPromotionPending";

    public static TreadShredProgress Instance { get; private set; }

    public PlayerProgression Progression { get; private set; }
    public DifficultyTier SelectedTier { get; private set; }

    public MissionReward? LastReward { get; private set; }


    public TierModifiers TierModifiers => ProgressionRules.Modifiers(SelectedTier);
    public float DamageMultiplier => UpgradeEffects.DamageMultiplier(Progression.Level(UpgradeTrack.Firepower))
        + SupplyRules.DamagePerUnit * Progression.Supply(SupplyTrack.Firepower);
    public float SpeedMultiplier => UpgradeEffects.SpeedMultiplier(Progression.Level(UpgradeTrack.Speed))
        + SupplyRules.SpeedPerUnit * Progression.Supply(SupplyTrack.Speed);
    public int ArmorHits => UpgradeEffects.ArmorHits(Progression.Level(UpgradeTrack.Armor))
        + SupplyRules.ArmorHitsPerUnit * Progression.Supply(SupplyTrack.Armor);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Ensure();
    }

    public static TreadShredProgress Ensure()
    {
        if (Instance != null)
            return Instance;

        var host = new GameObject("Tread Shred Progress");
        return host.AddComponent<TreadShredProgress>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Progression = new PlayerProgression(new PlayerPrefsProgressionStore(), TreadShredStore.Ensure().Wallet);
        if (TreadShredBoosts.Current.TakeLegacyOverdrive())
            Progression.AddSupply(SupplyTrack.Overdrive);
        var saved = (DifficultyTier)Mathf.Clamp(PlayerPrefs.GetInt(TierKey, 0), 0, (int)DifficultyTier.Elite);
        SelectedTier = Progression.IsUnlocked(saved) ? saved : DifficultyTier.Recruit;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void SelectTier(DifficultyTier tier)
    {
        if (!Progression.IsUnlocked(tier))
            return;

        SelectedTier = tier;
        PlayerPrefs.SetInt(TierKey, (int)tier);
        PlayerPrefs.Save();
    }

    public static int CurrentMission()
    {
        var name = SceneManager.GetActiveScene().name;
        return name.StartsWith("Lv") && int.TryParse(name.Substring(2), out var mission) ? mission : 0;
    }

    public int CurrentNumber()
    {
        var map = CurrentMission();
        return map < 1 || map > ProgressionRules.MissionCount ? 0 : Campaign.Number(SelectedTier, map);
    }

    public DifficultyTier? PendingPromotion =>
        PlayerPrefs.HasKey(PromotionKey) ? (DifficultyTier)PlayerPrefs.GetInt(PromotionKey) : (DifficultyTier?)null;

    public void PromotionPlayed()
    {
        PlayerPrefs.DeleteKey(PromotionKey);
        PlayerPrefs.Save();
    }

    public MissionReward? CompleteCurrentMission(bool won)
    {
        var mission = CurrentMission();
        if (mission < 1 || mission > ProgressionRules.MissionCount)
        {
            LastReward = null;
            return null;
        }

        LastReward = Progression.CompleteMission(SelectedTier, mission, won);
        if (won)
            Progression.SupplyMissionWon();
        if (LastReward.Value.UnlockedTier is DifficultyTier promoted)
        {
            PlayerPrefs.SetInt(PromotionKey, (int)promoted);
            PlayerPrefs.Save();
        }
        return LastReward;
    }
}
