namespace TreadShred.Analytics
{
    public static class TestPurchases
    {
        public const string AppStoreSandboxReceipt = "sandboxReceipt";

        public const string PlayStoreInstaller = "com.android.vending";

        public static bool AppStore(string receiptFileName) => receiptFileName == AppStoreSandboxReceipt;

        public static bool GooglePlay(string installerPackage, GooglePlayPurchase? purchase) =>
            installerPackage != PlayStoreInstaller ||
            (purchase != null && string.IsNullOrEmpty(JsonText.String(purchase.Value.PurchaseData, "orderId")));
    }
}
