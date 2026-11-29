using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using FieldDefinition = Mono.Cecil.FieldDefinition;
using MethodDefinition = Mono.Cecil.MethodDefinition;
using ModuleDefinition = Mono.Cecil.ModuleDefinition;
using TypeDefinition = Mono.Cecil.TypeDefinition;
using TypeReference = Mono.Cecil.TypeReference;

namespace BongoCatAutoClaim.Core;

[Flags]
public enum GameAutomationOptions
{
    None = 0,
    PawPass = 1,
    DuplicateExchange = 2,
    All = PawPass | DuplicateExchange
}

/// <summary>Connects the current game's own Paw Pass and Exchange actions without changing their eligibility rules.</summary>
internal static class GameAutomationPatch
{
    // The game does not expose a stable automation API. Changes to either action require a new local verification.
    private const string SupportedAssembly = "30BADB31A61225BB2379A525A338A71B0AAB1815E13DEBB421BA5C554BE84598";
    private const string PawPassMarker = "BongoCatAutoClaim_PawPass";
    private const string ExchangeMarker = "BongoCatAutoClaim_DuplicateExchangeBackground";
    private const string LegacyExchangeMarker = "BongoCatAutoClaim_DuplicateExchange";
    private const float BackgroundExchangeIntervalSeconds = 5f;

    public static bool IsSupportedOriginal(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).Equals(SupportedAssembly, StringComparison.Ordinal);

    public static byte[]? FindOriginal(byte[] installed, byte[]? backup, GameAutomationOptions installedOptions)
    {
        if (IsSupportedOriginal(installed)) return installed;
        if (backup is null || !IsSupportedOriginal(backup) || AssemblyId(backup) != AssemblyId(installed)) return null;

        var expected = PatchEngine.Analyze(Build(backup, installedOptions), inspectOnly: false);
        if (expected.PatchedBytes is { } patched && installed.AsSpan().SequenceEqual(patched))
            return backup;

        // Allow seamless upgrade from the earlier preview patch that hooked OpenExchange directly.
        if (HasLegacyExchangeMarker(installed) && PatchEngine.Analyze(installed, inspectOnly: true).AlreadyPatched)
            return backup;

        return null;
    }

    private static Guid AssemblyId(byte[] bytes)
    {
        using var reader = new PEReader(new MemoryStream(bytes, writable: false));
        var metadata = reader.GetMetadataReader();
        return metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
    }

    private static bool HasLegacyExchangeMarker(byte[] bytes)
    {
        using var reader = new PEReader(new MemoryStream(bytes, writable: false));
        MetadataReader metadata = reader.GetMetadataReader();
        foreach (var handle in metadata.TypeDefinitions)
        {
            var type = metadata.GetTypeDefinition(handle);
            if (!metadata.StringComparer.Equals(type.Name, "ItemExchange")) continue;
            return type.GetMethods().Any(method =>
                metadata.StringComparer.Equals(metadata.GetMethodDefinition(method).Name, LegacyExchangeMarker));
        }
        return false;
    }

    public static GameAutomationOptions Inspect(byte[] bytes)
    {
        using var reader = new PEReader(new MemoryStream(bytes, writable: false));
        MetadataReader metadata = reader.GetMetadataReader();
        GameAutomationOptions options = GameAutomationOptions.None;
        foreach (var handle in metadata.TypeDefinitions)
        {
            var type = metadata.GetTypeDefinition(handle);
            var option = metadata.GetString(type.Name) switch
            {
                "PawPassManager" => GameAutomationOptions.PawPass,
                "ItemExchange" => GameAutomationOptions.DuplicateExchange,
                _ => GameAutomationOptions.None
            };
            if (option == GameAutomationOptions.None) continue;
            string marker = option == GameAutomationOptions.PawPass ? PawPassMarker : ExchangeMarker;
            if (type.GetMethods().Any(method => metadata.StringComparer.Equals(metadata.GetMethodDefinition(method).Name, marker)))
                options |= option;
        }
        return options;
    }

    public static byte[] Build(byte[] original, GameAutomationOptions options)
    {
        if (options == GameAutomationOptions.None) return original;
        if (!IsSupportedOriginal(original)) throw new InvalidOperationException("Unsupported Bongo Cat build.");

        using var module = ModuleDefinition.ReadModule(new MemoryStream(original, writable: false), new ReaderParameters { InMemory = true });
        var manager = module.Types.Single(type => type.FullName == "BongoCat.PawPass.PawPassManager");
        var exchange = module.Types.Single(type => type.FullName == "BongoCat.ItemExchange");
        if (options.HasFlag(GameAutomationOptions.PawPass))
            AddPawPass(manager, AddBusyCheck(exchange, "_isExchanging"));
        if (options.HasFlag(GameAutomationOptions.DuplicateExchange))
            AddBackgroundExchange(module, exchange, AddBusyCheck(manager, "_isClaimingAll"));

        using var output = new MemoryStream();
        module.Write(output, new WriterParameters { Timestamp = 0 });
        return output.ToArray();
    }

    private static void AddPawPass(TypeDefinition manager, MethodDefinition exchangeBusy)
    {
        var showPass = FindMethod(manager, "ShowPass", 1);
        var claimAll = FindMethod(manager, "ClaimAll", 0);
        var marker = AddMethod(manager, PawPassMarker, manager.Module.TypeSystem.Void);
        var il = marker.Body.GetILProcessor();
        var done = Instruction.Create(OpCodes.Ret);
        SkipIfInventoryBusy(il, manager.Module, exchangeBusy, done);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, claimAll);
        il.Append(done);
        AppendCallAtReturn(showPass, marker);
    }

    private static void AddBackgroundExchange(ModuleDefinition module, TypeDefinition exchange, MethodDefinition pawPassBusy)
    {
        var pets = module.Types.Single(type => type.FullName == "BongoCat.Pets");
        var inventory = module.Types.Single(type => type.FullName == "BongoCat.CatInventory");
        var shopBusy = AddShopBusyCheck(module);

        var monoBehaviourType = FindTypeReference(module, "UnityEngine.MonoBehaviour");
        var exceptionType = FindTypeReference(module, "System.Exception");
        var objectImplicit = FindMemberReference(module, "System.Boolean UnityEngine.Object::op_Implicit(UnityEngine.Object)");
        var isActiveAndEnabled = FindMemberReference(module, "System.Boolean UnityEngine.Behaviour::get_isActiveAndEnabled()");
        var realtimeSinceStartup = FindMemberReference(module, "System.Single UnityEngine.Time::get_realtimeSinceStartup()");
        var debugLogError = FindMemberReference(module, "System.Void UnityEngine.Debug::LogError(System.Object)");

        var tryExchange = FindMethod(exchange, "TryExchange", 0);
        var tryBody = tryExchange.Body.Instructions;
        var cacheField = (FieldReference)tryBody.Single(i => i.OpCode == OpCodes.Ldsfld && ((FieldReference)i.Operand).Name == "<>9__53_0").Operand;
        var singletonField = (FieldReference)tryBody.Single(i => i.OpCode == OpCodes.Ldsfld && ((FieldReference)i.Operand).Name == "<>9").Operand;
        var selectorMethod = (MethodReference)tryBody.Single(i => i.OpCode == OpCodes.Ldftn).Operand;
        var funcCtor = (MethodReference)tryBody.Single(i => i.OpCode == OpCodes.Newobj).Operand;
        var selectNotNull = (MethodReference)tryBody.Single(i => i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "SelectNotNull").Operand;
        var toList = (MethodReference)tryBody.Single(i => i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "ToList").Operand;
        var startCoroutine = (MethodReference)tryBody.Single(i => i.OpCode == OpCodes.Call && ((MethodReference)i.Operand).Name == "StartCoroutine").Operand;

        var canFill = FindMethod(exchange, "CanFillExchangeWithDuplicates", 2);
        var qualityType = ((ByReferenceType)canFill.Parameters[1].ParameterType).ElementType;
        var exchangeRoutine = FindMethod(exchange, "ExchangeRoutine", 2);
        var itemListType = exchangeRoutine.Parameters[0].ParameterType;

        var nextGroupField = new FieldDefinition("BongoCatAutoClaim_nextGroup", FieldAttributes.Private, module.TypeSystem.Int32);
        exchange.Fields.Add(nextGroupField);

        var backgroundMethod = new MethodDefinition(ExchangeMarker,
            MethodAttributes.Assembly | MethodAttributes.HideBySig, module.TypeSystem.Void);
        backgroundMethod.Parameters.Add(new ParameterDefinition("runner", ParameterAttributes.None, monoBehaviourType));
        backgroundMethod.Body.InitLocals = true;
        exchange.Methods.Add(backgroundMethod);

        var invVar = new VariableDefinition(inventory);
        var firstGroupVar = new VariableDefinition(module.TypeSystem.Int32);
        var selectedGroupVar = new VariableDefinition(module.TypeSystem.Int32);
        var qualityVar = new VariableDefinition(qualityType);
        var tabsVar = new VariableDefinition(exchange.Fields.Single(f => f.Name == "CosmeticTabs").FieldType);
        var previousTabVar = new VariableDefinition(module.TypeSystem.Int32);
        var itemsVar = new VariableDefinition(itemListType);
        backgroundMethod.Body.Variables.Add(invVar);
        backgroundMethod.Body.Variables.Add(firstGroupVar);
        backgroundMethod.Body.Variables.Add(selectedGroupVar);
        backgroundMethod.Body.Variables.Add(qualityVar);
        backgroundMethod.Body.Variables.Add(tabsVar);
        backgroundMethod.Body.Variables.Add(previousTabVar);
        backgroundMethod.Body.Variables.Add(itemsVar);

        var il = backgroundMethod.Body.GetILProcessor();
        var done = Instruction.Create(OpCodes.Ret);

        // 1. Runner must be alive and active.
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Call, objectImplicit);
        il.Emit(OpCodes.Brfalse, done);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Callvirt, isActiveAndEnabled);
        il.Emit(OpCodes.Brfalse, done);

        // 2. Inventory must be ready and not currently fetching.
        il.Emit(OpCodes.Ldsfld, inventory.Fields.Single(f => f.Name == "Instance"));
        il.Emit(OpCodes.Stloc, invVar);
        il.Emit(OpCodes.Ldloc, invVar);
        il.Emit(OpCodes.Call, objectImplicit);
        il.Emit(OpCodes.Brfalse, done);
        il.Emit(OpCodes.Ldloc, invVar);
        il.Emit(OpCodes.Ldfld, inventory.Fields.Single(f => f.Name == "IsInitialized"));
        il.Emit(OpCodes.Brfalse, done);
        il.Emit(OpCodes.Ldloc, invVar);
        il.Emit(OpCodes.Ldfld, inventory.Fields.Single(f => f.Name == "FetchingItems"));
        il.Emit(OpCodes.Brtrue, done);

        // 3. Respect open UI, manual slots, and in-game favorite/event safety settings.
        foreach (var (getter, expected) in new[]
                 {
                     ("get_IsVisible", false),
                     ("get_HasItemsSlotted", false),
                     ("get_AllowFavoriteItems", false),
                     ("get_ExcludeEventItems", true)
                 })
        {
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, FindMethod(exchange, getter, 0));
            il.Emit(expected ? OpCodes.Brfalse : OpCodes.Brtrue, done);
        }
        var isExchangingField = exchange.Fields.Single(f => f.Name == "_isExchanging");
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, isExchangingField);
        il.Emit(OpCodes.Brtrue, done);

        // 4. Avoid overlapping with chest opening, shop buys, or Paw Pass claims.
        SkipIfInventoryBusy(il, module, pawPassBusy, done);
        il.Emit(OpCodes.Call, shopBusy);
        il.Emit(OpCodes.Brtrue, done);

        // 5. Alternate Cosmetics (0) and Emotes (1), falling back to the other group.
        var trySecond = Instruction.Create(OpCodes.Ldloc, firstGroupVar);
        var haveGroup = Instruction.Create(OpCodes.Ldloc, selectedGroupVar);

        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, nextGroupField);
        il.Emit(OpCodes.Stloc, firstGroupVar);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldloc, firstGroupVar);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ceq);
        il.Emit(OpCodes.Stfld, nextGroupField);

        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldloc, firstGroupVar);
        il.Emit(OpCodes.Ldloca, qualityVar);
        il.Emit(OpCodes.Call, canFill);
        il.Emit(OpCodes.Brfalse, trySecond);
        il.Emit(OpCodes.Ldloc, firstGroupVar);
        il.Emit(OpCodes.Stloc, selectedGroupVar);
        il.Emit(OpCodes.Br, haveGroup);

        il.Append(trySecond);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ceq);
        il.Emit(OpCodes.Stloc, selectedGroupVar);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldloc, selectedGroupVar);
        il.Emit(OpCodes.Ldloca, qualityVar);
        il.Emit(OpCodes.Call, canFill);
        il.Emit(OpCodes.Brfalse, done);

        // 6. Resolve the internal category tab index for the selected group.
        var loadEmoteTabs = Instruction.Create(OpCodes.Ldsfld, exchange.Fields.Single(f => f.Name == "EmoteTabs"));
        var storeTabs = Instruction.Create(OpCodes.Stloc, tabsVar);

        il.Append(haveGroup);
        il.Emit(OpCodes.Brtrue, loadEmoteTabs);
        il.Emit(OpCodes.Ldsfld, exchange.Fields.Single(f => f.Name == "CosmeticTabs"));
        il.Emit(OpCodes.Br, storeTabs);
        il.Append(loadEmoteTabs);
        il.Append(storeTabs);

        il.Emit(OpCodes.Ldloc, tabsVar);
        il.Emit(OpCodes.Brfalse, done);
        il.Emit(OpCodes.Ldloc, tabsVar);
        il.Emit(OpCodes.Ldlen);
        il.Emit(OpCodes.Conv_I4);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ble, done);

        // 7. Temporarily switch internal category tab without opening the Exchange UI, always restoring in finally.
        var currentTabField = exchange.Fields.Single(f => f.Name == "_currentCategoryTabIndex");
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, currentTabField);
        il.Emit(OpCodes.Stloc, previousTabVar);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldloc, tabsVar);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ldelem_I4);
        il.Emit(OpCodes.Stfld, currentTabField);

        var tryStart = Instruction.Create(OpCodes.Ldarg_0);
        var afterSlot = Instruction.Create(OpCodes.Ldarg_0);
        var finallyStart = Instruction.Create(OpCodes.Ldarg_0);

        il.Append(tryStart);
        il.Emit(OpCodes.Call, FindMethod(exchange, "SlotDuplicates", 0));
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, FindMethod(exchange, "UpdateInteractable", 0));
        il.Emit(OpCodes.Leave, afterSlot);

        il.Append(finallyStart);
        il.Emit(OpCodes.Ldloc, previousTabVar);
        il.Emit(OpCodes.Stfld, currentTabField);
        il.Emit(OpCodes.Endfinally);

        backgroundMethod.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally)
        {
            TryStart = tryStart,
            TryEnd = finallyStart,
            HandlerStart = finallyStart,
            HandlerEnd = afterSlot
        });

        // 8. Start ExchangeRoutine on the always-active runner if a full batch was slotted; otherwise clear partial slots.
        var clearPartial = Instruction.Create(OpCodes.Ldarg_0);
        var possibleField = exchange.Fields.Single(f => f.Name == "_possibleExchanges");

        il.Append(afterSlot);
        il.Emit(OpCodes.Ldfld, possibleField);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ble, clearPartial);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, isExchangingField);
        il.Emit(OpCodes.Brtrue, done);

        var callSelectNotNull = Instruction.Create(OpCodes.Call, selectNotNull);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, exchange.Fields.Single(f => f.Name == "_exchangeSlots"));
        il.Emit(OpCodes.Ldsfld, cacheField);
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Brtrue, callSelectNotNull);
        il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ldsfld, singletonField);
        il.Emit(OpCodes.Ldftn, selectorMethod);
        il.Emit(OpCodes.Newobj, funcCtor);
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Stsfld, cacheField);
        il.Append(callSelectNotNull);
        il.Emit(OpCodes.Call, toList);
        il.Emit(OpCodes.Stloc, itemsVar);

        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldloc, itemsVar);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, possibleField);
        il.Emit(OpCodes.Call, exchangeRoutine);
        il.Emit(OpCodes.Call, startCoroutine);
        il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ret);

        il.Append(clearPartial);
        il.Emit(OpCodes.Call, FindMethod(exchange, "UnslotAllItems", 0));
        il.Append(done);

        // 9. Hook a lightweight periodic check on Pets.Update() (always active in the main scene).
        if (pets.Methods.Any(m => m.Name == "Update" && !m.IsStatic && m.Parameters.Count == 0))
            throw new InvalidOperationException("Unexpected Pets.Update method already exists.");

        var nextExchangeField = new FieldDefinition("BongoCatAutoClaim_nextExchange", FieldAttributes.Private, module.TypeSystem.Single);
        pets.Fields.Add(nextExchangeField);

        var update = AddMethod(pets, "Update", module.TypeSystem.Void);
        update.Body.InitLocals = true;
        var nowVar = new VariableDefinition(module.TypeSystem.Single);
        var exchangeVar = new VariableDefinition(exchange);
        update.Body.Variables.Add(nowVar);
        update.Body.Variables.Add(exchangeVar);

        var uil = update.Body.GetILProcessor();
        var uDone = Instruction.Create(OpCodes.Ret);

        uil.Emit(OpCodes.Ldarg_0);
        uil.Emit(OpCodes.Ldfld, pets.Fields.Single(f => f.Name == "_init"));
        uil.Emit(OpCodes.Brfalse, uDone);

        uil.Emit(OpCodes.Call, realtimeSinceStartup);
        uil.Emit(OpCodes.Stloc, nowVar);
        uil.Emit(OpCodes.Ldloc, nowVar);
        uil.Emit(OpCodes.Ldarg_0);
        uil.Emit(OpCodes.Ldfld, nextExchangeField);
        uil.Emit(OpCodes.Blt, uDone);

        uil.Emit(OpCodes.Ldarg_0);
        uil.Emit(OpCodes.Ldloc, nowVar);
        uil.Emit(OpCodes.Ldc_R4, BackgroundExchangeIntervalSeconds);
        uil.Emit(OpCodes.Add);
        uil.Emit(OpCodes.Stfld, nextExchangeField);

        uil.Emit(OpCodes.Ldsfld, exchange.Fields.Single(f => f.Name == "Instance"));
        uil.Emit(OpCodes.Stloc, exchangeVar);
        uil.Emit(OpCodes.Ldloc, exchangeVar);
        uil.Emit(OpCodes.Call, objectImplicit);
        uil.Emit(OpCodes.Brfalse, uDone);

        var uTryStart = Instruction.Create(OpCodes.Ldloc, exchangeVar);
        var uCatchStart = Instruction.Create(OpCodes.Call, debugLogError);

        uil.Append(uTryStart);
        uil.Emit(OpCodes.Ldarg_0);
        uil.Emit(OpCodes.Callvirt, backgroundMethod);
        uil.Emit(OpCodes.Leave, uDone);

        uil.Append(uCatchStart);
        uil.Emit(OpCodes.Leave, uDone);
        uil.Append(uDone);

        update.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
        {
            CatchType = exceptionType,
            TryStart = uTryStart,
            TryEnd = uCatchStart,
            HandlerStart = uCatchStart,
            HandlerEnd = uDone
        });
    }

    private static MethodDefinition AddShopBusyCheck(ModuleDefinition module)
    {
        var shop = module.Types.Single(type => type.FullName == "BongoCat.Shop");
        var shopItem = module.Types.Single(type => type.FullName == "BongoCat.ShopItem");
        var objectImplicit = FindMemberReference(module, "System.Boolean UnityEngine.Object::op_Implicit(UnityEngine.Object)");

        var isWaiting = new MethodDefinition("BongoCatAutoClaim_IsWaiting",
            MethodAttributes.Assembly | MethodAttributes.HideBySig, module.TypeSystem.Boolean);
        shopItem.Methods.Add(isWaiting);
        var wil = isWaiting.Body.GetILProcessor();
        wil.Emit(OpCodes.Ldarg_0);
        wil.Emit(OpCodes.Ldfld, shopItem.Fields.Single(f => f.Name == "_waitingForServer"));
        wil.Emit(OpCodes.Ret);

        var isShopBusy = new MethodDefinition("BongoCatAutoClaim_IsShopBusy",
            MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig, module.TypeSystem.Boolean);
        isShopBusy.Body.InitLocals = true;
        shop.Methods.Add(isShopBusy);

        var shopVar = new VariableDefinition(shop);
        var itemVar = new VariableDefinition(shopItem);
        isShopBusy.Body.Variables.Add(shopVar);
        isShopBusy.Body.Variables.Add(itemVar);

        var openingChestField = shop.Fields.Single(f => f.Name == "_openingChest");
        var shopItemField = shop.Fields.Single(f => f.Name == "_shopItem");

        var sil = isShopBusy.Body.GetILProcessor();
        var retTrue = Instruction.Create(OpCodes.Ldc_I4_1);
        var checkEmote = Instruction.Create(OpCodes.Ldsfld, shop.Fields.Single(f => f.Name == "EmoteShop"));
        var retFalse = Instruction.Create(OpCodes.Ldc_I4_0);

        sil.Emit(OpCodes.Ldsfld, shop.Fields.Single(f => f.Name == "NormalShop"));
        EmitSingleShopBusyCheck(sil, shopVar, itemVar, objectImplicit, openingChestField, shopItemField, isWaiting, checkEmote, retTrue);

        sil.Append(checkEmote);
        EmitSingleShopBusyCheck(sil, shopVar, itemVar, objectImplicit, openingChestField, shopItemField, isWaiting, retFalse, retTrue);

        sil.Append(retFalse);
        sil.Emit(OpCodes.Ret);
        sil.Append(retTrue);
        sil.Emit(OpCodes.Ret);
        return isShopBusy;
    }

    private static void EmitSingleShopBusyCheck(
        ILProcessor il,
        VariableDefinition shopVar,
        VariableDefinition itemVar,
        MethodReference objectImplicit,
        FieldDefinition openingChestField,
        FieldDefinition shopItemField,
        MethodDefinition isWaiting,
        Instruction nextTarget,
        Instruction busyTarget)
    {
        il.Emit(OpCodes.Stloc, shopVar);
        il.Emit(OpCodes.Ldloc, shopVar);
        il.Emit(OpCodes.Call, objectImplicit);
        il.Emit(OpCodes.Brfalse, nextTarget);
        il.Emit(OpCodes.Ldloc, shopVar);
        il.Emit(OpCodes.Ldfld, openingChestField);
        il.Emit(OpCodes.Brtrue, busyTarget);
        il.Emit(OpCodes.Ldloc, shopVar);
        il.Emit(OpCodes.Ldfld, shopItemField);
        il.Emit(OpCodes.Stloc, itemVar);
        il.Emit(OpCodes.Ldloc, itemVar);
        il.Emit(OpCodes.Call, objectImplicit);
        il.Emit(OpCodes.Brfalse, nextTarget);
        il.Emit(OpCodes.Ldloc, itemVar);
        il.Emit(OpCodes.Call, isWaiting);
        il.Emit(OpCodes.Brtrue, busyTarget);
    }

    private static MethodDefinition AddBusyCheck(TypeDefinition type, string busyFieldName)
    {
        var existing = type.Methods.FirstOrDefault(m => m.Name == "BongoCatAutoClaim_IsInventoryBusy");
        if (existing is not null) return existing;

        var method = new MethodDefinition("BongoCatAutoClaim_IsInventoryBusy",
            MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig, type.Module.TypeSystem.Boolean);
        type.Methods.Add(method);
        var instance = type.Fields.Single(field => field.Name == "Instance");
        var busyField = type.Fields.Single(field => field.Name == busyFieldName);
        var objectImplicit = FindMemberReference(type.Module, "System.Boolean UnityEngine.Object::op_Implicit(UnityEngine.Object)");
        var il = method.Body.GetILProcessor();
        var noInstance = Instruction.Create(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ldsfld, instance);
        il.Emit(OpCodes.Call, objectImplicit);
        il.Emit(OpCodes.Brfalse, noInstance);
        il.Emit(OpCodes.Ldsfld, instance);
        il.Emit(OpCodes.Ldfld, busyField);
        il.Emit(OpCodes.Ret);
        il.Append(noInstance);
        il.Emit(OpCodes.Ret);
        return method;
    }

    private static void SkipIfInventoryBusy(ILProcessor il, ModuleDefinition module, MethodDefinition busyCheck, Instruction done)
    {
        var chest = module.Types.Single(type => type.FullName == "Steam.ChestExchanger");
        il.Emit(OpCodes.Ldsfld, chest.Fields.Single(field => field.Name == "IsExchanging"));
        il.Emit(OpCodes.Brtrue, done);
        il.Emit(OpCodes.Call, busyCheck);
        il.Emit(OpCodes.Brtrue, done);
    }

    private static void AppendCallAtReturn(MethodDefinition target, MethodDefinition callback)
    {
        var last = target.Body.Instructions.Last();
        if (last.OpCode != OpCodes.Ret) throw new InvalidOperationException("Unexpected game callback return.");
        last.OpCode = OpCodes.Ldarg_0; // Preserve existing branches to the return.
        var il = target.Body.GetILProcessor();
        il.Emit(OpCodes.Call, callback);
        il.Emit(OpCodes.Ret);
    }

    private static MethodDefinition AddMethod(TypeDefinition type, string name, TypeReference returnType)
    {
        var method = new MethodDefinition(name, Mono.Cecil.MethodAttributes.Private | Mono.Cecil.MethodAttributes.HideBySig, returnType);
        type.Methods.Add(method);
        return method;
    }

    private static MethodDefinition FindMethod(TypeDefinition type, string name, int parameterCount) =>
        type.Methods.Single(method => method.Name == name && !method.IsStatic && method.Parameters.Count == parameterCount);

    private static MethodReference FindMemberReference(ModuleDefinition module, string fullName) =>
        (MethodReference)module.GetMemberReferences().Single(member => member.FullName == fullName);

    private static TypeReference FindTypeReference(ModuleDefinition module, string fullName) =>
        module.GetTypeReferences().Single(type => type.FullName == fullName);
}
