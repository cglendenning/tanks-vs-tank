using System;
using System.Collections.Generic;
using System.Linq;
using TreadShred.Economy;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.SceneManagement;

public sealed class TreadShredStore : MonoBehaviour, IPurchaseGateway
{
    public static TreadShredStore Instance { get; private set; }

    public GemWallet Wallet { get; private set; }

    private StoreController storeController;
    private PurchaseFlow purchases;
    private readonly Dictionary<string, Product> productsById = new Dictionary<string, Product>();

    private readonly Dictionary<string, (string ProductId, double Price, string Currency)> awaitingAttribution =
        new Dictionary<string, (string ProductId, double Price, string Currency)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Ensure();
    }

    public static TreadShredStore Ensure()
    {
        if (Instance != null)
            return Instance;

        var host = new GameObject("Tread Shred Store");
        return host.AddComponent<TreadShredStore>();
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
        Wallet = new GemWallet(new PlayerPrefsWalletStore());
        Wallet.GrantStarterIfNeeded();
        OpenStarterPackWindowAfterAskFreeStart();
        purchases = new PurchaseFlow(Wallet, this, () => IsAvailable(GemCatalog.StarterPack.ProductId),
            warChestAvailable: () => IsAvailable(GemCatalog.WarChest.ProductId) && !TreadShredProgress.Ensure().Progression.WarChestRunning);
        SceneManager.sceneLoaded += OnSceneLoaded;
        ConnectStore();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        DetachStoreEvents();
        productsById.Clear();
        Instance = null;
    }

    public OfferPlan PlanFor(GemOffer offer)
    {
        return purchases.PlanFor(GemCatalog.Cost(offer));
    }

    public OfferPlan PlanFor(int cost)
    {
        return purchases.PlanFor(cost);
    }

    public bool StarterPackOnSale => purchases.StarterPackOnSale;

    public bool WarChestOnSale => purchases.WarChestOnSale;

    public TimeSpan StarterPackTimeLeft => purchases.StarterPackTimeLeft;

    public string PriceFor(GemPack pack)
    {
        var product = FindProduct(pack.ProductId);
        return product != null ? product.metadata.localizedPriceString : null;
    }

    public void RedeemOffer(GemOffer offer, Action onApplied, Action<string> onStatus)
    {
        SpendOrBuy(GemCatalog.Cost(offer), onApplied, onStatus);
    }

    public void SpendOrBuy(int cost, Action onApplied, Action<string> onStatus)
    {
        purchases.Request(() => purchases.SpendOrBuy(cost, onApplied, onStatus), onStatus);
    }

    public bool PurchaseInProgress => purchases.InProgress;

    public PurchaseFlow Purchases => purchases;

    public void Release(Action<string> onStatus)
    {
        if (purchases.Release(onStatus))
            Debug.Log("[Store] Purchase screen closed; a delivered order will credit its gems only.");
    }

    public void BuyPack(GemPack pack, Action onCredited, Action<string> onStatus)
    {
        purchases.Request(() => purchases.BuyPack(pack, onCredited, onStatus), onStatus);
    }

    bool IPurchaseGateway.TryStartPurchase(string productId)
    {
        var product = FindProduct(productId);
        if (product == null || !product.availableToPurchase)
        {
            Debug.LogWarning("[Store] Gem pack unavailable: " + productId);
            return false;
        }

        storeController.PurchaseProduct(product);
        return true;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        purchases.Abandon();
        OpenStarterPackWindowAfterAskFreeStart();
    }

    private void OpenStarterPackWindowAfterAskFreeStart()
    {
        if (!TreadShredAskFreeStart.InProgress)
            Wallet.OpenStarterPackWindow(DateTime.UtcNow);
    }

    private Product FindProduct(string productId)
    {
        if (string.IsNullOrEmpty(productId))
            return null;
        if (productsById.TryGetValue(productId, out var cached))
            return cached;
        if (storeController == null)
            return null;
        var products = storeController.GetProducts();
        if (products == null)
            return null;
        Product found = null;
        foreach (var product in products)
        {
            if (product == null || product.definition == null)
                continue;
            var id = product.definition.id;
            productsById[id] = product;
            if (id == productId)
                found = product;
        }
        return found;
    }

    private bool IsAvailable(string productId)
    {
        var product = FindProduct(productId);
        return product != null && product.availableToPurchase;
    }

    private void DetachStoreEvents()
    {
        if (storeController == null)
            return;
        storeController.OnStoreConnected -= OnStoreConnected;
        storeController.OnStoreDisconnected -= OnStoreDisconnected;
        storeController.OnProductsFetched -= OnProductsFetched;
        storeController.OnProductsFetchFailed -= OnProductsFetchFailed;
        storeController.OnPurchasesFetched -= OnPurchasesFetched;
        storeController.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
        storeController.OnPurchasePending -= OnPurchasePending;
        storeController.OnPurchaseConfirmed -= OnPurchaseConfirmed;
        storeController.OnPurchaseFailed -= OnPurchaseFailed;
        storeController.OnPurchaseDeferred -= OnPurchaseDeferred;
    }

    private async void ConnectStore()
    {
        storeController = UnityIAPServices.StoreController();
        storeController.OnStoreConnected += OnStoreConnected;
        storeController.OnStoreDisconnected += OnStoreDisconnected;
        storeController.OnProductsFetched += OnProductsFetched;
        storeController.OnProductsFetchFailed += OnProductsFetchFailed;
        storeController.OnPurchasesFetched += OnPurchasesFetched;
        storeController.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
        storeController.OnPurchasePending += OnPurchasePending;
        storeController.OnPurchaseConfirmed += OnPurchaseConfirmed;
        storeController.OnPurchaseFailed += OnPurchaseFailed;
        storeController.OnPurchaseDeferred += OnPurchaseDeferred;
        storeController.ProcessPendingOrdersOnPurchasesFetched(true);

        try
        {
            await storeController.Connect();
        }
        catch (Exception error)
        {
            Debug.LogError("[Store] Could not connect to the store: " + error.Message);
        }
    }

    private void OnStoreConnected()
    {
        storeController.FetchProducts(GemCatalog.Packs
            .Append(GemCatalog.StarterPack)
            .Append(GemCatalog.WarChest)
            .Select(pack => new ProductDefinition(pack.ProductId, ProductType.Consumable))
            .ToList());
    }

    private void OnStoreDisconnected(StoreConnectionFailureDescription description)
    {
        Debug.LogWarning("[Store] Disconnected: " + description.message);
    }

    private void OnProductsFetched(List<Product> products)
    {
        productsById.Clear();
        if (products != null)
        {
            for (var i = 0; i < products.Count; i++)
            {
                var product = products[i];
                if (product != null && product.definition != null)
                    productsById[product.definition.id] = product;
            }
        }
        Debug.Log("[Store] Fetched " + (products != null ? products.Count : 0) + " gem packs.");
        storeController.FetchPurchases();
    }

    private void OnProductsFetchFailed(ProductFetchFailed failure)
    {
        Debug.LogWarning("[Store] Gem pack fetch failed for " + failure.FailedFetchProducts.Count +
                         " products: " + failure.FailureReason);
    }

    private void OnPurchasesFetched(Orders orders)
    {
        Debug.Log("[Store] Existing purchases fetched.");
    }

    private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription failure)
    {
        Debug.LogWarning("[Store] Existing purchase fetch failed: " + failure.message);
    }

    private void OnPurchasePending(PendingOrder order)
    {
        var product = order.CartOrdered.Items().FirstOrDefault()?.Product;
        if (product == null)
        {
            Debug.LogError("[Store] Pending order has no product; leaving it unconfirmed.");
            return;
        }

        if (purchases.OrderDelivered(product.definition.id, order.Info.TransactionID, out var result) ==
            OrderOutcome.LeaveUnconfirmed)
        {
            Debug.LogError("[Store] Unknown product purchased, not confirming: " + product.definition.id);
            return;
        }

        Debug.Log("[Store] " + result + " " + product.definition.id + "; balance " + Wallet.Balance);
        if (result == CreditResult.Credited)
        {
            if (product.definition.id == GemCatalog.WarChest.ProductId)
                TreadShredProgress.Ensure().Progression.EquipWarChest();
            else if (product.definition.id == GemCatalog.StarterPack.ProductId)
                TreadShredProgress.Ensure().Progression.EquipStarterPack();
            var test = TreadShredTestPurchase.IsTest(order.Info.Receipt);
            TreadShredAnalytics.Log(PurchaseEvent(test, product.definition.id,
                (double)product.metadata.localizedPrice, product.metadata.isoCurrencyCode, order.Info.TransactionID));
            if (!test)
                awaitingAttribution[order.Info.TransactionID] =
                    (product.definition.id, (double)product.metadata.localizedPrice, product.metadata.isoCurrencyCode);
        }
        storeController.ConfirmPurchase(order);
    }

    private static TreadShred.Analytics.AnalyticsEvent PurchaseEvent(bool test, string productId, double price, string currency,
        string transactionId) => test
        ? TreadShred.Analytics.GameEvents.TestPurchase(productId, price, currency, transactionId)
        : TreadShred.Analytics.GameEvents.GemPackPurchased(productId, price, currency, transactionId);

    private void OnPurchaseConfirmed(Order order)
    {
        if (order is FailedOrder failed)
        {
            Debug.LogWarning("[Store] Purchase confirmation failed: " + failed.FailureReason + " " + failed.Details);
            return;
        }

        if (awaitingAttribution.TryGetValue(order.Info.TransactionID, out var credited))
        {
            awaitingAttribution.Remove(order.Info.TransactionID);
            TreadShredAttribution.PurchaseConfirmed(credited.ProductId, credited.Price, credited.Currency, order.Info.Receipt);
        }
    }

    private void OnPurchaseFailed(FailedOrder order)
    {
        Debug.LogWarning("[Store] Purchase failed: " + order.FailureReason + " " + order.Details);
        purchases.PurchaseFailed(order.FailureReason == PurchaseFailureReason.UserCancelled);
    }

    private void OnPurchaseDeferred(DeferredOrder order)
    {
        Debug.Log("[Store] Purchase awaiting approval.");
        purchases.PurchaseDeferred();
    }
}
