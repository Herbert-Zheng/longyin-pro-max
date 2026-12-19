public sealed partial class LongYinProMaxPlugin
{
    private static void TrySyncExternalOverlay()
    {
        var now = Time.realtimeSinceStartup;
        if (_lastExternalOverlaySyncRealtime >= 0f &&
            now < _lastExternalOverlaySyncRealtime + ExternalOverlaySyncIntervalSeconds)
        {
            return;
        }

        _lastExternalOverlaySyncRealtime = now;
        TryProcessExternalOverlayCommand();
        WriteExternalOverlayState();
    }

    private static void TryProcessExternalOverlayCommand()
    {
        var path = GetExternalOverlayCommandPath();
        if (!File.Exists(path))
        {
            return;
        }

        ExternalOverlayCommandFile? payload;
        try
        {
            payload = JsonSerializer.Deserialize<ExternalOverlayCommandFile>(
                File.ReadAllText(path),
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to parse external overlay command from {path}: {ex.Message}");
            SetExternalOverlayStatusMessage($"外部浮窗指令读取失败：{ex.Message}");
            TryDeleteFile(path);
            return;
        }

        if (payload == null ||
            payload.version != ExternalOverlayProtocolVersion ||
            string.IsNullOrWhiteSpace(payload.requestId) ||
            string.IsNullOrWhiteSpace(payload.action))
        {
            SetExternalOverlayStatusMessage("外部浮窗指令格式无效，已忽略。");
            TryDeleteFile(path);
            return;
        }

        if (string.Equals(payload.requestId, _lastExternalOverlayRequestId, StringComparison.Ordinal))
        {
            TryDeleteFile(path);
            return;
        }

        _lastExternalOverlayRequestId = payload.requestId;

        switch (payload.action.Trim().ToLowerInvariant())
        {
            case "buy-shop":
                TryBuyCurrentShop(payload.shopKey, out var message, out var tradeUi);
                PushPlayerLog(message);
                if (tradeUi != null)
                {
                    RefreshTradeUi(tradeUi);
                }

                UpdateShopOwnershipUiState();

                break;
            default:
                SetExternalOverlayStatusMessage($"外部浮窗指令不受支持：{payload.action}");
                break;
        }

        TryDeleteFile(path);
    }

    private static void WriteExternalOverlayState()
    {
        try
        {
            var player = TryGetPlayerHero();
            var playerMoney = TryGetHeroMoney(player);
            ShopOwnershipContext context = null!;
            var inShop = _shopOwnershipEnabled.Value &&
                TryResolveCurrentShopOwnershipContext(out context);
            OwnedShopRecord? ownedRecord = null;
            var isOwned = inShop && _ownedShops.TryGetValue(context.ShopKey, out ownedRecord);
            var canBuy = inShop && !isOwned && playerMoney.GetValueOrDefault() >= ShopOwnershipBuyPrice;

            var payload = new ExternalOverlayStateFile
            {
                version = ExternalOverlayProtocolVersion,
                updatedAtUtc = DateTime.UtcNow.ToString("O"),
                statusMessage = _externalOverlayStatusMessage,
                statusChangedAtUtc = _externalOverlayStatusChangedAtUtc,
                worldDate = FormatDate(TryGetWorldDateSnapshot()),
                saveSlotId = _currentShopOwnershipSaveSlotId >= 0
                    ? _currentShopOwnershipSaveSlotId
                    : _loadedShopOwnershipSourceSlotId,
                ownedShopCount = _ownedShops.Count,
                playerMoney = playerMoney,
                inShop = inShop,
                shopKey = inShop ? context.ShopKey : null,
                shopName = inShop ? context.ShopName : null,
                shopOwned = isOwned,
                canBuyShop = canBuy,
                buyPrice = ShopOwnershipBuyPrice,
                purchasedOn = isOwned && ownedRecord != null ? ownedRecord.PurchasedOn : null,
                lastProcessedRequestId = string.IsNullOrWhiteSpace(_lastExternalOverlayRequestId) ? null : _lastExternalOverlayRequestId
            };

            WriteJsonAtomically(GetExternalOverlayStatePath(), payload);
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to write external overlay state: {ex.Message}");
        }
    }

    private static void SetExternalOverlayStatusMessage(string message)
    {
        _externalOverlayStatusMessage = string.IsNullOrWhiteSpace(message) ? "状态未知" : message.Trim();
        _externalOverlayStatusChangedAtUtc = DateTime.UtcNow.ToString("O");
    }

    private static string GetExternalOverlayRootPath()
    {
        return Paths.ConfigPath;
    }

    private static string GetExternalOverlayStatePath()
    {
        return Path.Combine(GetExternalOverlayRootPath(), ExternalOverlayStateFileName);
    }

    private static string GetExternalOverlayCommandPath()
    {
        return Path.Combine(GetExternalOverlayRootPath(), ExternalOverlayCommandFileName);
    }

    private static void WriteJsonAtomically<TPayload>(string path, TPayload payload)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = path + ".tmp";
        File.WriteAllText(
            tempPath,
            JsonSerializer.Serialize(
                payload,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                }));
        File.Move(tempPath, path, true);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
