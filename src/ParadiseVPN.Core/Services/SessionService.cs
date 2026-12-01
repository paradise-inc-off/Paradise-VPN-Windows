using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Networking;

namespace ParadiseVPN.Core.Services;

public sealed record AccountSnapshot(
    UserProfile User,
    SubscriptionInfo? Subscription,
    string? SubscriptionUrl,
    BalanceInfo Balance,
    IReadOnlyList<DeviceInfo> Devices,
    IReadOnlyList<RenewalOption> RenewalOptions,
    IReadOnlyList<PaymentMethodInfo> PaymentMethods,
    ReferralInfo? Referral,
    GiftConfig? Gifts,
    TicketListResponse? Tickets,
    TrialInfo? Trial);

public sealed class SessionService(CabinetApiClient cabinet)
{
    public Task<PurchaseOptions> GetPurchaseOptionsAsync() => cabinet.GetPurchaseOptionsAsync();
    public Task<ActionMessage> PurchaseTariffAsync(long tariffId, int days) => cabinet.PurchaseTariffAsync(tariffId, days);
    public bool HasStoredSession => cabinet.HasStoredSession;

    public async Task<AccountSnapshot> LoadAsync(CancellationToken cancellationToken = default)
    {
        var userTask = cabinet.GetMeAsync(cancellationToken);
        var subscriptionTask = cabinet.GetSubscriptionAsync(cancellationToken);
        var balanceTask = cabinet.GetBalanceAsync(cancellationToken);
        var paymentMethodsTask = OptionalAsync(
            cabinet.GetPaymentMethodsAsync(cancellationToken),
            (IReadOnlyList<PaymentMethodInfo>)[], cancellationToken);
        var referralTask = OptionalNullableAsync(cabinet.GetReferralInfoAsync(cancellationToken), cancellationToken);
        var giftsTask = OptionalNullableAsync(cabinet.GetGiftConfigAsync(cancellationToken), cancellationToken);
        var ticketsTask = OptionalNullableAsync(cabinet.GetTicketsAsync(5, cancellationToken), cancellationToken);
        var trialTask = OptionalNullableAsync(cabinet.GetTrialInfoAsync(cancellationToken), cancellationToken);
        await Task.WhenAll(userTask, subscriptionTask, balanceTask);

        var subscriptionEnvelope = await subscriptionTask;
        string? subscriptionUrl = subscriptionEnvelope.Subscription?.SubscriptionUrl;
        if (VpnAccessPolicy.HasActivePlan(subscriptionEnvelope.Subscription, DateTimeOffset.UtcNow) && string.IsNullOrWhiteSpace(subscriptionUrl))
        {
            var connection = await OptionalNullableAsync(cabinet.GetConnectionLinkAsync(cancellationToken), cancellationToken);
            subscriptionUrl = connection?.EffectiveUrl;
        }

        IReadOnlyList<DeviceInfo> devices = [];
        IReadOnlyList<RenewalOption> renewalOptions = [];
        if (subscriptionEnvelope.HasSubscription)
        {
            var devicesTask = OptionalNullableAsync(cabinet.GetDevicesAsync(cancellationToken), cancellationToken);
            var renewalTask = OptionalAsync(
                cabinet.GetRenewalOptionsAsync(subscriptionEnvelope.Subscription?.Id, cancellationToken),
                (IReadOnlyList<RenewalOption>)[], cancellationToken);
            var deviceResponse = await devicesTask;
            devices = deviceResponse?.Devices ?? [];
            renewalOptions = await renewalTask;
        }

        return new AccountSnapshot(
            await userTask,
            subscriptionEnvelope.Subscription,
            subscriptionUrl,
            await balanceTask,
            devices,
            renewalOptions,
            await paymentMethodsTask,
            await referralTask,
            await giftsTask,
            await ticketsTask,
            await trialTask);
    }

    public Task<AuthResponse> LoginAsync(string email, string password, CancellationToken cancellationToken = default) =>
        cabinet.LoginAsync(email, password, cancellationToken);

    public Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default) =>
        cabinet.RequestPasswordResetAsync(email, cancellationToken);

    public Task<LegalConsent> GetLegalConsentAsync(string language = "ru", CancellationToken cancellationToken = default) =>
        cabinet.GetLegalConsentAsync(language, cancellationToken);

    public Task<RegisterResponse> RegisterAsync(
        string firstName,
        string email,
        string password,
        IReadOnlyList<string> acceptedDocuments,
        CancellationToken cancellationToken = default) =>
        cabinet.RegisterAsync(email, password, firstName, "ru", acceptedDocuments, cancellationToken);

    public Task<TelegramDeepLink> RequestTelegramLoginAsync(CancellationToken cancellationToken = default) =>
        cabinet.RequestTelegramLoginAsync(cancellationToken);

    public Task<AuthResponse?> PollTelegramLoginAsync(string token, CancellationToken cancellationToken = default) =>
        cabinet.PollTelegramLoginAsync(token, cancellationToken);

    public Task<DeviceListResponse> RefreshDevicesAsync(CancellationToken cancellationToken = default) =>
        cabinet.GetDevicesAsync(cancellationToken);

    public Task<RenewalResult> RenewSubscriptionAsync(int periodDays, SubscriptionInfo subscription, CancellationToken cancellationToken = default) =>
        cabinet.RenewSubscriptionAsync(periodDays, subscription, cancellationToken);

    public Task<ActionMessage> RenameDeviceAsync(string hwid, string? name, long? subscriptionId, CancellationToken cancellationToken = default) =>
        cabinet.RenameDeviceAsync(hwid, name, subscriptionId, cancellationToken);

    public Task<ActionMessage> DeleteDeviceAsync(string hwid, long? subscriptionId, CancellationToken cancellationToken = default) =>
        cabinet.DeleteDeviceAsync(hwid, subscriptionId, cancellationToken);

    public Task<TopUpInfo> CreateTopUpAsync(long amountKopeks, string paymentMethod, string? paymentOption, CancellationToken cancellationToken = default) =>
        cabinet.CreateTopUpAsync(amountKopeks, paymentMethod, paymentOption, cancellationToken);

    public Task<ActionMessage> ActivatePromoAsync(string code, long? subscriptionId, CancellationToken cancellationToken = default) =>
        cabinet.ActivatePromoAsync(code, subscriptionId, cancellationToken);

    public Task<AutopayResult> UpdateAutopayAsync(bool enabled, int daysBefore, long? subscriptionId, CancellationToken cancellationToken = default) =>
        cabinet.UpdateAutopayAsync(enabled, daysBefore, subscriptionId, cancellationToken);

    public Task<ActionMessage> ActivateGiftAsync(string code, CancellationToken cancellationToken = default) =>
        cabinet.ActivateGiftAsync(code, cancellationToken);

    public Task<GiftListResponse> GetGiftsListAsync(CancellationToken cancellationToken = default) =>
        cabinet.GetGiftsListAsync(cancellationToken);

    public Task<GiftBuyResponse> BuyGiftAsync(long tariffId, int periodDays, string paymentMode = "balance", string? paymentMethod = null, CancellationToken cancellationToken = default) =>
        cabinet.BuyGiftAsync(tariffId, periodDays, paymentMode, paymentMethod, cancellationToken);

    public Task<DevicePriceResponse> GetDevicePriceAsync(int devices = 1, long? subscriptionId = null, CancellationToken cancellationToken = default) =>
        cabinet.GetDevicePriceAsync(devices, subscriptionId, cancellationToken);

    public Task<DeviceReductionInfo> GetDeviceReductionInfoAsync(long? subscriptionId = null, CancellationToken cancellationToken = default) =>
        cabinet.GetDeviceReductionInfoAsync(subscriptionId, cancellationToken);

    public Task<DevicePurchaseResult> PurchaseDevicesAsync(int devices, long? subscriptionId = null, CancellationToken cancellationToken = default) =>
        cabinet.PurchaseDevicesAsync(devices, subscriptionId, cancellationToken);

    public Task<DeviceReduceResult> ReduceDevicesAsync(int newLimit, long? subscriptionId = null, CancellationToken cancellationToken = default) =>
        cabinet.ReduceDevicesAsync(newLimit, subscriptionId, cancellationToken);

    public Task RevokeSubscriptionAsync(long? subscriptionId = null, CancellationToken cancellationToken = default) =>
        cabinet.RevokeSubscriptionAsync(subscriptionId, cancellationToken);

    public Task<TicketInfo> CreateTicketAsync(string title, string message, CancellationToken cancellationToken = default) =>
        cabinet.CreateTicketAsync(title, message, cancellationToken);

    public Task<TicketDetailInfo> GetTicketAsync(long ticketId, CancellationToken cancellationToken = default) =>
        cabinet.GetTicketAsync(ticketId, cancellationToken);

    public Task<TicketMessageInfo> AddTicketMessageAsync(long ticketId, string message, CancellationToken cancellationToken = default) =>
        cabinet.AddTicketMessageAsync(ticketId, message, cancellationToken);

    public Task<SubscriptionInfo> ActivateTrialAsync(CancellationToken cancellationToken = default) =>
        cabinet.ActivateTrialAsync(cancellationToken);

    public Task LogoutAsync(CancellationToken cancellationToken = default) => cabinet.LogoutAsync(cancellationToken);

    private static async Task<T> OptionalAsync<T>(Task<T> task, T fallback, CancellationToken cancellationToken)
    {
        try
        {
            return await task;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return fallback;
        }
    }

    private static async Task<T?> OptionalNullableAsync<T>(Task<T> task, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await task;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }
}
