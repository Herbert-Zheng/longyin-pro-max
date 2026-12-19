public sealed partial class LongYinProMaxPlugin
{
    private static void ShowStartMenuPostfix()
    {
        ResetDeferredRelationshipBonusLogs("StartMenu.ShowStartMenu");
        ResetBreakthroughRerollState("StartMenu.ShowStartMenu");
        ResetCraftRerollState("StartMenu.ShowStartMenu");
        ResetSpeEnhanceRerollState("StartMenu.ShowStartMenu");
        ResetYellowCraneCandidateRefreshState("StartMenu.ShowStartMenu");
        ClearShopOwnershipRuntimeState("StartMenu.ShowStartMenu");
        ResetStudySkillTimeScalingState("StartMenu.ShowStartMenu");
    }

    private static void ShowMainMenuPostfix()
    {
        ResetLoverAchievementRepairState();
        ResetDeferredRelationshipBonusLogs("GameTitle.ShowMainMenu");
        ResetBreakthroughRerollState("GameTitle.ShowMainMenu");
        ResetCraftRerollState("GameTitle.ShowMainMenu");
        ResetSpeEnhanceRerollState("GameTitle.ShowMainMenu");
        ResetYellowCraneCandidateRefreshState("GameTitle.ShowMainMenu");
        ClearShopOwnershipRuntimeState("GameTitle.ShowMainMenu");
        ResetStudySkillTimeScalingState("GameTitle.ShowMainMenu");
    }

    private static void SaveSlotButtonClickedPrefix(int saveID)
    {
        _pendingShopOwnershipSaveSlotId = saveID;
    }

    private static void SureSavePostfix(string param)
    {
        var saveSlotId = TryResolveSaveSlotId(param) ?? (_pendingShopOwnershipSaveSlotId >= 0 ? _pendingShopOwnershipSaveSlotId : null);
        _pendingShopOwnershipSaveSlotId = -1;
        if (!saveSlotId.HasValue)
        {
            LoggerInstance.LogWarning("Shop ownership save sync skipped because the confirmed save slot could not be resolved.");
            SetExternalOverlayStatusMessage("模组档案同步失败：无法识别当前存档槽。");
            return;
        }

        _currentShopOwnershipSaveSlotId = saveSlotId.Value;
        _loadedShopOwnershipSourceSlotId = saveSlotId.Value;
        SaveOwnedShopsForSlot(saveSlotId.Value, "SaveLoadMenu.SureSave");
        SetExternalOverlayStatusMessage($"模组档案已同步到存档槽 {saveSlotId.Value}。");
    }

    private static void LoadRecentGamePrefix(SaveLoadMenuController __instance)
    {
        ResetLoverAchievementRepairState();
        ResetDeferredRelationshipBonusLogs("SaveLoadMenu.LoadRecentGame");
        ResetBreakthroughRerollState("SaveLoadMenu.LoadRecentGame");
        ResetCraftRerollState("SaveLoadMenu.LoadRecentGame");
        ResetSpeEnhanceRerollState("SaveLoadMenu.LoadRecentGame");
        ResetYellowCraneCandidateRefreshState("SaveLoadMenu.LoadRecentGame");
        int? saveSlotId = null;
        try
        {
            saveSlotId = __instance?.GetRecentSaveSlotID();
        }
        catch
        {
        }

        if (!saveSlotId.HasValue || saveSlotId.Value < 0)
        {
            LoggerInstance.LogWarning("Shop ownership load sync skipped because the recent save slot could not be resolved.");
            SetExternalOverlayStatusMessage("读取最近存档失败：无法识别存档槽。");
            return;
        }

        LoadOwnedShopsForSlot(saveSlotId.Value, "SaveLoadMenu.LoadRecentGame");
    }

    private static void LoadGamePrefix(int saveID)
    {
        ResetLoverAchievementRepairState();
        ResetDeferredRelationshipBonusLogs("SaveLoadMenu.LoadGame");
        ResetBreakthroughRerollState("SaveLoadMenu.LoadGame");
        ResetCraftRerollState("SaveLoadMenu.LoadGame");
        ResetSpeEnhanceRerollState("SaveLoadMenu.LoadGame");
        ResetYellowCraneCandidateRefreshState("SaveLoadMenu.LoadGame");
        if (saveID < 0)
        {
            LoggerInstance.LogWarning($"Shop ownership load sync skipped because load slot {saveID} is invalid.");
            SetExternalOverlayStatusMessage("读取存档失败：存档槽编号无效。");
            return;
        }

        LoadOwnedShopsForSlot(saveID, "SaveLoadMenu.LoadGame");
    }

    private static void ClearShopOwnershipRuntimeState(string source)
    {
        _currentShopOwnershipSaveSlotId = -1;
        _loadedShopOwnershipSourceSlotId = -1;
        _pendingShopOwnershipSaveSlotId = -1;
        _ownedShops.Clear();
        _lastExternalOverlayRequestId = string.Empty;
        HideShopOwnershipOverlay();
        SetExternalOverlayStatusMessage("已回到标题界面，等待新的存档载入。");

        if (_traceMode.Value)
        {
            LoggerInstance.LogInfo($"Shop ownership runtime state cleared from {source}.");
        }
    }

    private static string GetOwnedShopSavePath(int saveSlotId)
    {
        var folder = Path.Combine(Paths.ConfigPath, ShopOwnershipSaveFolderName);
        return Path.Combine(folder, $"slot-{saveSlotId}.json");
    }

    private static void LoadOwnedShopsForSlot(int saveSlotId, string source)
    {
        _loadedShopOwnershipSourceSlotId = saveSlotId;
        _currentShopOwnershipSaveSlotId = -1;
        _pendingShopOwnershipSaveSlotId = -1;
        _ownedShops.Clear();

        var path = GetOwnedShopSavePath(saveSlotId);
        if (!File.Exists(path))
        {
            SetExternalOverlayStatusMessage($"已从存档槽 {saveSlotId} 读取，当前没有店铺产业记录。下次保存时才会绑定新的写入存档槽。");
            if (_traceMode.Value)
            {
                LoggerInstance.LogInfo($"Shop ownership load found no sidecar for slot {saveSlotId} at {path} from {source}.");
            }

            return;
        }

        try
        {
            var text = File.ReadAllText(path);
            var payload = JsonSerializer.Deserialize<ShopOwnershipSaveFile>(
                text,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            if (payload == null)
            {
                LoggerInstance.LogWarning($"Shop ownership sidecar at {path} was empty. Starting with no owned shops.");
                return;
            }

            if (payload.version != ShopOwnershipSaveVersion)
            {
                LoggerInstance.LogWarning(
                    $"Shop ownership sidecar at {path} has unsupported version {payload.version}. Expected {ShopOwnershipSaveVersion}.");
                return;
            }

            if (payload.shops == null)
            {
                return;
            }

            foreach (var entry in payload.shops)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.shopKey))
                {
                    continue;
                }

                _ownedShops[entry.shopKey] = new OwnedShopRecord
                {
                    ShopKey = entry.shopKey,
                    ShopName = entry.shopName?.Trim() ?? entry.shopKey,
                    AreaId = entry.areaId,
                    BuildingId = entry.buildingId,
                    BuyPrice = Math.Max(0, entry.buyPrice),
                    PurchasedOn = entry.purchasedOn?.Trim() ?? string.Empty
                };
            }

            LoggerInstance.LogInfo(
                $"Shop ownership loaded {_ownedShops.Count} owned shop(s) for slot {saveSlotId} from {path} via {source}.");
            SetExternalOverlayStatusMessage($"已从存档槽 {saveSlotId} 读取到 {_ownedShops.Count} 间已买下的店铺。下次保存时才会绑定新的写入存档槽。");
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to load shop ownership sidecar for slot {saveSlotId} from {path}: {ex.Message}");
            SetExternalOverlayStatusMessage($"读取模组店铺档案失败：{ex.Message}");
        }
    }

    private static void SaveOwnedShopsForSlot(int saveSlotId, string source)
    {
        if (saveSlotId < 0)
        {
            LoggerInstance.LogWarning($"Shop ownership save skipped from {source} because slot {saveSlotId} is invalid.");
            return;
        }

        var path = GetOwnedShopSavePath(saveSlotId);
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (_ownedShops.Count == 0)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                if (_traceMode.Value)
                {
                    LoggerInstance.LogInfo($"Shop ownership save removed empty sidecar for slot {saveSlotId} via {source}.");
                }

                return;
            }

            var payload = new ShopOwnershipSaveFile
            {
                version = ShopOwnershipSaveVersion,
                shops = _ownedShops.Values
                    .OrderBy(static entry => entry.ShopKey, StringComparer.Ordinal)
                    .Select(
                        static entry => new ShopOwnershipSaveEntry
                        {
                            shopKey = entry.ShopKey,
                            shopName = entry.ShopName,
                            areaId = entry.AreaId,
                            buildingId = entry.BuildingId,
                            buyPrice = entry.BuyPrice,
                            purchasedOn = entry.PurchasedOn
                        })
                    .ToList()
            };

            File.WriteAllText(
                path,
                JsonSerializer.Serialize(
                    payload,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    }));
            LoggerInstance.LogInfo(
                $"Shop ownership saved {_ownedShops.Count} owned shop(s) for slot {saveSlotId} to {path} via {source}.");
        }
        catch (Exception ex)
        {
            LoggerInstance.LogWarning($"Failed to save shop ownership sidecar for slot {saveSlotId} to {path}: {ex.Message}");
        }
    }

    private static int? TryResolveSaveSlotId(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var digits = new string(text.Where(char.IsDigit).ToArray());
        if (digits.Length == 0 || !int.TryParse(digits, out var slotId))
        {
            return null;
        }

        return slotId;
    }
}
