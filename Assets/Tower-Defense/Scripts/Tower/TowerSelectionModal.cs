using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Build choices and purchase callbacks presented by GameplayToolkitView.</summary>
public sealed class TowerSelectionModal : MonoBehaviour
{
    public static TowerSelectionModal Instance { get; private set; }
    public UnityEvent onOpened;
    public UnityEvent onClosed;

    private readonly List<BuildOffer> offers = new();
    private Action<TowerOption> onPick;
    private int revision;
    private bool isOpen;
    private string heading = LocalizationKeys.ChooseBuilding;

    public sealed class BuildOffer
    {
        public TowerOption Option { get; }
        public int CurrentLevel { get; }
        public int? Cost { get; }
        public string ActionText => GameLocalization.Text(actionText);
        private readonly string actionText;
        public bool Available { get; }
        public bool Selected { get; }
        internal WallGate.GateMode? Mode { get; set; }
        private readonly Action activate;

        public BuildOffer(TowerOption option, int currentLevel, int? cost, string actionText,
            bool available, Action activate, bool selected = false)
        {
            Option = option;
            CurrentLevel = currentLevel;
            Cost = cost;
            this.actionText = actionText;
            Available = available;
            this.activate = activate;
            Selected = selected;
        }

        public void Activate() { if (Available) activate?.Invoke(); }
    }

    public bool IsOpen => isOpen;
    internal bool IsGateControls { get; private set; }
    public int Revision => revision;
    public string Heading => GameLocalization.Text(heading);
    public IReadOnlyList<BuildOffer> ActiveOffers => offers;
    public TowerPlacementZone Owner { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnEnable() { if (Instance == null) Instance = this; }
    private void OnDisable() { if (Instance == this) Instance = null; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void Open(IReadOnlyList<TowerOption> options, Action<TowerOption> onPick,
        TowerPlacementZone owner = null)
    {
        if (PlayerWallet.Instance == null)
        {
            Debug.LogError("[TowerSelectionModal] A PlayerWallet is required to show build options.", this);
            return;
        }
        this.onPick = onPick;
        Owner = owner;
        ClearEntries();
        heading = options.Count == 1 ? LocalizationKeys.BuildSingle : LocalizationKeys.ChooseBuilding;
        int coins = PlayerWallet.Instance.Coins;
        foreach (TowerOption option in options)
        {
            if (option == null || option.prefab == null) continue;
            TowerOption captured = option;
            int cardRevision = revision;
            int cost = owner != null ? owner.GetOptionCost(option) : option.cost;
            offers.Add(new BuildOffer(option, 0, cost, LocalizationKeys.Build, coins >= cost,
                () => { if (isOpen && revision == cardRevision) HandlePick(captured); }));
        }
        isOpen = true;
        onOpened?.Invoke();
    }

    public void OpenUpgrade(TowerOption option, int currentLevel, int? cost, bool unlocked,
        Func<bool> purchase, TowerPlacementZone owner)
    {
        if (PlayerWallet.Instance == null || option == null || option.prefab == null) return;
        ClearEntries();
        onPick = null;
        Owner = owner;
        heading = LocalizationKeys.BuildingLevels;
        string action = !cost.HasValue ? LocalizationKeys.BuildingMax :
            !unlocked ? LocalizationKeys.UpgradeCore : LocalizationKeys.BuildingUpgrade;
        bool canBuy = cost.HasValue && unlocked && PlayerWallet.Instance.Coins >= cost.Value;
        int cardRevision = revision;
        offers.Add(new BuildOffer(option, currentLevel, cost, action, canBuy, () =>
        {
            if (!isOpen || Owner != owner || revision != cardRevision || !canBuy) return;
            if (purchase()) Close();
        }));
        isOpen = true;
        onOpened?.Invoke();
    }

    public void Close()
    {
        bool wasOpen = isOpen;
        onPick = null;
        Owner = null;
        ClearEntries();
        isOpen = false;
        if (wasOpen) onClosed?.Invoke();
    }

    internal void OpenGateControls(TowerPlacementZone owner, WallGate gate, PlayerHealth player)
    {
        ClearEntries();
        onPick = null;
        Owner = owner;
        heading = LocalizationKeys.GateMode;
        IsGateControls = true;
        int cardRevision = revision;
        AddMode(WallGate.GateMode.Automatic, LocalizationKeys.GateModeAuto);
        AddMode(WallGate.GateMode.LockedOpen, LocalizationKeys.GateModeOpen);
        AddMode(WallGate.GateMode.LockedClosed, LocalizationKeys.GateModeClosed);
        if (owner.CanUpgradeGate(gate, player))
            offers.Add(new BuildOffer(null, 0, null, LocalizationKeys.Upgrade, true, () =>
            {
                if (isOpen && revision == cardRevision) owner.OpenGateUpgrade(gate, player);
            }));
        isOpen = true;
        onOpened?.Invoke();

        void AddMode(WallGate.GateMode mode, string label)
        {
            offers.Add(new BuildOffer(null, 0, null, label, true, () =>
            {
                if (isOpen && revision == cardRevision && owner.TrySetGateMode(gate, player, mode)) Close();
            }, gate.Mode == mode) { Mode = mode });
        }
    }

    private void HandlePick(TowerOption option)
    {
        Action<TowerOption> callback = onPick;
        Close();
        callback?.Invoke(option);
    }

    private void ClearEntries()
    {
        revision++;
        offers.Clear();
        IsGateControls = false;
    }
}
