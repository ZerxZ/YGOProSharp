using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Threading;
using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot.Game.AI.Polyglot
{
    /// <summary>
    /// 跨语言混合模式 JSON-RPC 2.0 卡组执行器（Python / TypeScript / Go / Rust / 任意外部进程通用）。
    /// <para>
    /// 设计特点：
    /// 1. 继承自 <see cref="DefaultExecutor"/>，仅对外部脚本在 <c>windbot/initialize</c> 握手中显式订阅的 <c>rules</c>（卡密+动作类型）与 <c>hooks</c> 发起跨语言回调；
    /// 2. 未订阅的卡片决策、阶段切换、攻防计算直接在 C# 进程内以微秒级调用 <see cref="DefaultExecutor"/> 完成，也可在 JSON-RPC 响应中通过 <c>"defaultRule"</c> 委托任意内置规则；
    /// 3. 完整遵守战争迷雾（对手暗牌仅输出 <c>id: 0</c> 与本地化里侧称呼），并根据当前 Bot 的 <c>Locale</c> 自动填充本地化卡名、阶段名与 <see cref="HintMsg"/> 提示文本；
    /// 4. 内置超时熔断与异常回退，外部进程超时或返回 <c>{"handled": false}</c> 时平滑回退到 <see cref="DefaultExecutor"/>，绝不卡死对局。
    /// </para>
    /// </summary>
    public sealed class JsonRpcDeckExecutor : DefaultExecutor, IDisposable
    {
        private readonly IJsonRpcBotTransport _transport;
        private readonly HashSet<string> _subscribedHooks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly string _targetDeckName;
        private readonly string _effectiveLocale;
        private readonly int _timeoutMilliseconds;
        private readonly bool _throwOnError;
        private long _nextRequestId;
        private bool _disposed;

        public string TargetDeckName => _targetDeckName;
        public string ActiveLocale => _effectiveLocale;
        public int TimeoutMilliseconds => _timeoutMilliseconds;
        public bool IsDisposed => _disposed;
        public IReadOnlyCollection<string> SubscribedHooks => _subscribedHooks;

        public JsonRpcDeckExecutor(
            GameAI ai,
            Duel duel,
            IJsonRpcBotTransport transport,
            string targetDeckName,
            string defaultDeckFile = null,
            int timeoutMilliseconds = 1500,
            bool throwOnError = false)
            : base(ai, duel)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _targetDeckName = string.IsNullOrWhiteSpace(targetDeckName) ? "JsonRpcDeck" : targetDeckName.Trim();
            _effectiveLocale = WindBotLocalization.NormalizeLocale(ai?.Game?.Locale ?? WindBotRuntime.Locale) ?? WindBotLocalization.EnUs;
            _timeoutMilliseconds = Math.Clamp(timeoutMilliseconds, 50, 15000);
            _throwOnError = throwOnError;
            Deck = defaultDeckFile;

            try
            {
                PerformInitializeHandshake();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private void PerformInitializeHandshake()
        {
            JsonObject initParams = new JsonObject
            {
                ["protocolVersion"] = "1.0",
                ["deckName"] = _targetDeckName,
                ["defaultDeckFile"] = Deck,
                ["botName"] = AI?.Game?.Username ?? "WindBot",
                ["locale"] = _effectiveLocale
            };

            JsonObject result = InvokeRpc("windbot/initialize", initParams, isLifecycle: true);
            if (result == null)
                return;

            ApplySideChannelDirectives(result);

            string declaredDeckFile = GetStringProp(result, "deckFile") ?? GetStringProp(result, "deck");
            if (!string.IsNullOrWhiteSpace(declaredDeckFile))
                Deck = declaredDeckFile.Trim();

            if (result["hooks"] is JsonArray hooksArray)
            {
                foreach (JsonNode item in hooksArray)
                {
                    string hookName = item?.GetValue<string>()?.Trim();
                    if (!string.IsNullOrWhiteSpace(hookName))
                        _subscribedHooks.Add(NormalizeHookName(hookName));
                }
            }

            if (result["rules"] is JsonArray rulesArray)
            {
                int ruleSeq = 0;
                foreach (JsonNode item in rulesArray)
                {
                    if (item is not JsonObject ruleObj)
                        continue;

                    string typeStr = GetStringProp(ruleObj, "type") ?? "Activate";
                    if (!Enum.TryParse(typeStr, ignoreCase: true, out ExecutorType execType))
                        continue;

                    int cardId = GetIntProp(ruleObj, "cardId", -1);
                    string builtInDefaultRule = GetStringProp(ruleObj, "defaultRule");
                    string ruleId = GetStringProp(ruleObj, "ruleId") ?? $"rule_{++ruleSeq}_{execType}_{cardId}";

                    // 纯内置规则映射：直接在 C# 进程内绑定 DefaultExecutor 方法，零跨进程开销
                    if (!string.IsNullOrWhiteSpace(builtInDefaultRule) &&
                        !GetBoolProp(ruleObj, "remote", false))
                    {
                        string capturedRuleName = builtInDefaultRule.Trim();
                        AddExecutor(execType, cardId, () =>
                        {
                            if (TryInvokeBuiltInDefaultRule(capturedRuleName, out bool ok))
                                return ok;
                            return false;
                        });
                        continue;
                    }

                    string capturedId = ruleId;
                    ExecutorType capturedType = execType;
                    int capturedCardId = cardId;
                    string fallbackDefaultRule = builtInDefaultRule;

                    AddExecutor(capturedType, capturedCardId, () =>
                        InvokeCardRuleCallback(capturedId, capturedType, capturedCardId, fallbackDefaultRule));
                }
            }
        }

        private bool InvokeCardRuleCallback(string ruleId, ExecutorType executorType, int registeredCardId, string fallbackDefaultRule)
        {
            if (_disposed)
                return false;

            JsonObject payload = new JsonObject
            {
                ["ruleId"] = ruleId,
                ["executorType"] = executorType.ToString(),
                ["registeredCardId"] = registeredCardId,
                ["card"] = SerializeCard(Card, isOwnPerspective: true),
                ["activateDescription"] = ActivateDescription,
                ["currentTiming"] = CurrentTiming,
                ["state"] = BuildDuelStateJson()
            };

            JsonObject result = InvokeRpc("windbot/card_rule", payload);
            if (result == null)
            {
                if (!string.IsNullOrWhiteSpace(fallbackDefaultRule) &&
                    TryInvokeBuiltInDefaultRule(fallbackDefaultRule, out bool fbRes))
                {
                    return fbRes;
                }
                return false;
            }

            ApplySideChannelDirectives(result);

            string delegatedDefault = GetStringProp(result, "defaultRule");
            if (!string.IsNullOrWhiteSpace(delegatedDefault) &&
                TryInvokeBuiltInDefaultRule(delegatedDefault, out bool delegatedRes))
            {
                return delegatedRes;
            }

            if (result.TryGetPropertyValue("execute", out JsonNode execNode) && execNode != null)
                return TryReadBool(execNode, false);

            if (result.TryGetPropertyValue("result", out JsonNode resNode) && resNode != null)
                return TryReadBool(resNode, false);

            return false;
        }

        public override int OnRockPaperScissors()
        {
            if (!HasHook("OnRockPaperScissors"))
                return base.OnRockPaperScissors();

            JsonObject res = InvokeHookRpc("OnRockPaperScissors", new JsonObject());
            if (res != null && TryGetHandledInt(res, "choice", out int choice) && choice >= 1 && choice <= 3)
                return choice;

            return base.OnRockPaperScissors();
        }

        public override bool OnSelectHand()
        {
            if (!HasHook("OnSelectHand"))
                return base.OnSelectHand();

            JsonObject res = InvokeHookRpc("OnSelectHand", new JsonObject());
            if (res != null && TryGetHandledBool(res, "goFirst", out bool goFirst))
                return goFirst;

            return base.OnSelectHand();
        }

        public override void OnNewTurn()
        {
            base.OnNewTurn();
            if (HasHook("OnNewTurn"))
                InvokeHookRpc("OnNewTurn", new JsonObject { ["state"] = BuildDuelStateJson() });
        }

        public override void OnNewPhase()
        {
            base.OnNewPhase();
            if (HasHook("OnNewPhase"))
                InvokeHookRpc("OnNewPhase", new JsonObject { ["state"] = BuildDuelStateJson() });
        }

        public override void OnChaining(int player, ClientCard card)
        {
            base.OnChaining(player, card);
            if (HasHook("OnChaining"))
            {
                InvokeHookRpc("OnChaining", new JsonObject
                {
                    ["player"] = player,
                    ["card"] = SerializeCard(card, isOwnPerspective: player == 0),
                    ["state"] = BuildDuelStateJson()
                });
            }
        }

        public override bool OnPreActivate(ClientCard card)
        {
            if (!HasHook("OnPreActivate"))
                return base.OnPreActivate(card);

            JsonObject res = InvokeHookRpc("OnPreActivate", new JsonObject
            {
                ["card"] = SerializeCard(card, isOwnPerspective: true),
                ["state"] = BuildDuelStateJson()
            });

            if (res != null && TryGetHandledBool(res, "allow", out bool allow))
                return allow;

            return base.OnPreActivate(card);
        }

        public override bool OnSelectYesNo(int desc)
        {
            if (!HasHook("OnSelectYesNo"))
                return base.OnSelectYesNo(desc);

            JsonObject res = InvokeHookRpc("OnSelectYesNo", new JsonObject
            {
                ["description"] = desc,
                ["state"] = BuildDuelStateJson()
            });

            if (res != null && TryGetHandledBool(res, "yes", out bool yes))
                return yes;

            return base.OnSelectYesNo(desc);
        }

        public override int OnSelectOption(IList<int> options)
        {
            if (!HasHook("OnSelectOption") || options == null || options.Count == 0)
                return base.OnSelectOption(options);

            JsonArray optArray = new JsonArray();
            for (int i = 0; i < options.Count; i++)
                optArray.Add(options[i]);

            JsonObject res = InvokeHookRpc("OnSelectOption", new JsonObject
            {
                ["options"] = optArray,
                ["state"] = BuildDuelStateJson()
            });

            if (res != null && TryGetHandledInt(res, "index", out int idx) && idx >= 0 && idx < options.Count)
                return idx;

            return base.OnSelectOption(options);
        }

        public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
        {
            if (!HasHook("OnSelectPosition") || positions == null || positions.Count == 0)
                return base.OnSelectPosition(cardId, positions);

            JsonArray posArray = new JsonArray();
            for (int i = 0; i < positions.Count; i++)
            {
                posArray.Add(new JsonObject
                {
                    ["value"] = (int)positions[i],
                    ["name"] = positions[i].ToString()
                });
            }

            JsonObject res = InvokeHookRpc("OnSelectPosition", new JsonObject
            {
                ["cardId"] = cardId,
                ["cardName"] = ResolveLocalizedCardName(cardId),
                ["positions"] = posArray,
                ["state"] = BuildDuelStateJson()
            });

            if (res != null)
            {
                if (TryGetHandledInt(res, "position", out int posVal) && positions.Contains((CardPosition)posVal))
                    return (CardPosition)posVal;

                string posName = GetStringProp(res, "positionName");
                if (!string.IsNullOrWhiteSpace(posName) &&
                    Enum.TryParse(posName.Trim(), ignoreCase: true, out CardPosition parsedPos) &&
                    positions.Contains(parsedPos))
                {
                    return parsedPos;
                }
            }

            return base.OnSelectPosition(cardId, positions);
        }

        public override int OnSelectPlace(int selectHint, int player, CardLocation location, int available)
        {
            if (!HasHook("OnSelectPlace"))
                return base.OnSelectPlace(selectHint, player, location, available);

            JsonObject res = InvokeHookRpc("OnSelectPlace", new JsonObject
            {
                ["hint"] = selectHint,
                ["hintText"] = WindBotLocalization.FormatHintMsg(selectHint, _effectiveLocale),
                ["player"] = player,
                ["location"] = (int)location,
                ["locationText"] = WindBotLocalization.FormatLocation(location, _effectiveLocale),
                ["availableMask"] = available,
                ["state"] = BuildDuelStateJson()
            });

            if (res != null && TryGetHandledInt(res, "zoneMask", out int mask) && (mask & available) != 0)
                return mask & available;

            return base.OnSelectPlace(selectHint, player, location, available);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (!HasHook("OnSelectCard") || cards == null || cards.Count == 0)
                return base.OnSelectCard(cards, min, max, hint, cancelable);

            IList<ClientCard> selected = TryInvokeCardSelectionHook("OnSelectCard", cards, min, max, hint, cancelable);
            return selected ?? base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (!HasHook("OnSelectTribute") || cards == null || cards.Count == 0)
                return base.OnSelectTribute(cards, min, max, hint, cancelable);

            IList<ClientCard> selected = TryInvokeCardSelectionHook("OnSelectTribute", cards, min, max, hint, cancelable);
            return selected ?? base.OnSelectTribute(cards, min, max, hint, cancelable);
        }

        public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
        {
            if (!HasHook("OnBattle") || attackers == null)
                return base.OnBattle(attackers, defenders);

            JsonObject res = InvokeHookRpc("OnBattle", new JsonObject
            {
                ["attackers"] = SerializeCardList(attackers, isOwnPerspective: true),
                ["defenders"] = SerializeCardList(defenders, isOwnPerspective: false),
                ["state"] = BuildDuelStateJson()
            });

            if (res != null && GetBoolProp(res, "handled", true))
            {
                string action = (GetStringProp(res, "action") ?? string.Empty).Trim().ToLowerInvariant();
                if (action == "to_end" || action == "end_phase")
                    return AI.ToEndPhase();
                if (action == "to_m2" || action == "main2")
                    return AI.ToMainPhase2();
                if (action == "attack")
                {
                    int atkIdx = GetIntProp(res, "attackerIndex", -1);
                    int defIdx = GetIntProp(res, "defenderIndex", -1);
                    if (atkIdx >= 0 && atkIdx < attackers.Count)
                    {
                        ClientCard attacker = attackers[atkIdx];
                        ClientCard defender = defenders != null && defIdx >= 0 && defIdx < defenders.Count
                            ? defenders[defIdx]
                            : null;
                        return AI.Attack(attacker, defender);
                    }
                }
            }

            return base.OnBattle(attackers, defenders);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            try
            {
                if (HasHook("OnDispose"))
                    InvokeRpc("windbot/dispose", new JsonObject { ["deckName"] = _targetDeckName }, isLifecycle: true);
            }
            catch
            {
            }
            finally
            {
                _disposed = true;
                _transport.Dispose();
            }
        }

        private IList<ClientCard> TryInvokeCardSelectionHook(
            string hookName,
            IList<ClientCard> candidates,
            int min,
            int max,
            int hint,
            bool cancelable)
        {
            JsonArray candidateArray = new JsonArray();
            for (int i = 0; i < candidates.Count; i++)
            {
                ClientCard c = candidates[i];
                bool own = c != null && c.Controller == 0;
                JsonObject obj = SerializeCard(c, isOwnPerspective: own) ?? new JsonObject();
                obj["candidateIndex"] = i;
                candidateArray.Add(obj);
            }

            JsonObject res = InvokeHookRpc(hookName, new JsonObject
            {
                ["candidates"] = candidateArray,
                ["min"] = min,
                ["max"] = max,
                ["hint"] = hint,
                ["hintText"] = WindBotLocalization.FormatHintMsg(hint, _effectiveLocale),
                ["cancelable"] = cancelable,
                ["state"] = BuildDuelStateJson()
            });

            if (res == null || !GetBoolProp(res, "handled", true))
                return null;

            if (cancelable && GetBoolProp(res, "cancel", false))
                return new List<ClientCard>();

            if (res["selectedIndices"] is not JsonArray idxArray)
                return null;

            List<ClientCard> chosen = new List<ClientCard>();
            HashSet<int> used = new HashSet<int>();
            foreach (JsonNode node in idxArray)
            {
                if (node == null)
                    continue;
                int idx = TryReadInt(node, -1);
                if (idx >= 0 && idx < candidates.Count && used.Add(idx))
                    chosen.Add(candidates[idx]);
                if (chosen.Count >= max)
                    break;
            }

            if (chosen.Count < min && !(cancelable && chosen.Count == 0))
                return null;

            return chosen;
        }

        private JsonObject InvokeHookRpc(string hookName, JsonObject hookParams)
        {
            hookParams["hook"] = hookName;
            JsonObject result = InvokeRpc("windbot/hook", hookParams);
            if (result != null)
                ApplySideChannelDirectives(result);
            return result;
        }

        private JsonObject InvokeRpc(string method, JsonObject @params, bool isLifecycle = false)
        {
            if (_disposed)
                return null;

            long reqId = Interlocked.Increment(ref _nextRequestId);
            JsonObject request = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = reqId,
                ["method"] = method,
                ["params"] = @params
            };

            try
            {
                JsonObject response = _transport.SendRequest(request, _timeoutMilliseconds);
                if (response == null)
                    return null;

                if (response["id"] is JsonValue respIdVal)
                {
                    bool idMatch = (respIdVal.TryGetValue(out long respLong) && respLong == reqId) ||
                                   (respIdVal.TryGetValue(out string respStr) && long.TryParse(respStr, out long parsedLong) && parsedLong == reqId);
                    if (!idMatch)
                    {
                        Logger.WriteErrorLine($"[Polyglot:{_targetDeckName}] Mismatched JSON-RPC response id (expected {reqId}, got {respIdVal}).");
                        if (_throwOnError)
                            throw new InvalidOperationException($"Mismatched JSON-RPC response id for '{method}'.");
                        return null;
                    }
                }

                if (response["error"] is JsonObject errObj)
                {
                    string errMsg = GetStringProp(errObj, "message") ?? "Unknown JSON-RPC error";
                    Logger.WriteErrorLine($"[Polyglot:{_targetDeckName}] RPC '{method}' error: {errMsg}");
                    if (_throwOnError)
                        throw new InvalidOperationException($"JSON-RPC error in '{method}': {errMsg}");
                    return null;
                }

                return response["result"] as JsonObject;
            }
            catch (Exception ex)
            {
                Logger.WriteErrorLine($"[Polyglot:{_targetDeckName}] RPC '{method}' failed ({ex.GetType().Name}): {ex.Message}");
                if (_throwOnError || (isLifecycle && _throwOnError))
                    throw;
                return null;
            }
        }

        private void ApplySideChannelDirectives(JsonObject result)
        {
            if (result == null)
                return;

            string thought = GetStringProp(result, "thought");
            if (!string.IsNullOrWhiteSpace(thought))
            {
                string trimmed = thought.Trim();
                if (trimmed.Length > 240)
                    trimmed = trimmed.Substring(0, 240);
                LuaDeckExecutor.EmitExternalThought(_targetDeckName, Duel?.Turn ?? 0, Duel?.Phase.ToString() ?? "Lobby", trimmed, AI?.Game?.RoomInfo);
            }

            string chat = GetStringProp(result, "chat");
            if (!string.IsNullOrWhiteSpace(chat) && AI?.Game != null && AI.Game._chat)
            {
                string cleanChat = chat.Replace("\r", " ").Replace("\n", " ").Trim();
                if (cleanChat.Length > 120)
                    cleanChat = cleanChat.Substring(0, 120);
                AI.Game.Chat(cleanChat);
            }
        }

        private JsonObject BuildDuelStateJson()
        {
            DuelPhase phase = Duel != null ? Duel.Phase : 0;
            return new JsonObject
            {
                ["locale"] = _effectiveLocale,
                ["turn"] = Duel?.Turn ?? 0,
                ["player"] = Duel?.Player ?? 0,
                ["isFirst"] = Duel?.IsFirst ?? true,
                ["phase"] = (int)phase,
                ["phaseName"] = phase.ToString(),
                ["phaseText"] = WindBotLocalization.FormatPhase(phase, _effectiveLocale),
                ["lifePoints"] = new JsonArray(Bot?.LifePoints ?? 8000, Enemy?.LifePoints ?? 8000),
                ["bot"] = BuildFieldJson(Bot, isOwnPerspective: true),
                ["enemy"] = BuildFieldJson(Enemy, isOwnPerspective: false),
                ["chainCount"] = Duel?.CurrentChain?.Count ?? 0
            };
        }

        private JsonObject BuildFieldJson(ClientField field, bool isOwnPerspective)
        {
            if (field == null)
                return new JsonObject();

            return new JsonObject
            {
                ["lifePoints"] = field.LifePoints,
                ["deckCount"] = field.Deck?.Count ?? 0,
                ["extraCount"] = field.ExtraDeck?.Count ?? 0,
                ["handCount"] = field.Hand?.Count ?? 0,
                ["hand"] = SerializeCardList(field.Hand, isOwnPerspective),
                ["monsterZone"] = SerializeCardList(field.MonsterZone, isOwnPerspective),
                ["spellZone"] = SerializeCardList(field.SpellZone, isOwnPerspective),
                ["graveyard"] = SerializeCardList(field.Graveyard, isOwnPerspective: true),
                ["banished"] = SerializeCardList(field.Banished, isOwnPerspective)
            };
        }

        private JsonArray SerializeCardList(IList<ClientCard> cards, bool isOwnPerspective)
        {
            JsonArray arr = new JsonArray();
            if (cards == null)
                return arr;

            for (int i = 0; i < cards.Count; i++)
            {
                ClientCard c = cards[i];
                if (c == null)
                    continue;
                arr.Add(SerializeCard(c, isOwnPerspective));
            }

            return arr;
        }

        private JsonObject SerializeCard(ClientCard card, bool isOwnPerspective)
        {
            if (card == null)
                return null;

            // 严格遵守战争迷雾：对手未知暗牌（协议未下发卡密 Id == 0）绝不暴露任何猜测信息，仅输出本地化里侧称呼
            bool hidden = !isOwnPerspective && card.Id == 0;
            int visibleId = hidden ? 0 : card.Id;
            string localizedName = visibleId > 0
                ? ResolveLocalizedCardName(visibleId, card.Name)
                : WindBotLocalization.GetFacedownMonsterName(_effectiveLocale);

            return new JsonObject
            {
                ["id"] = visibleId,
                ["name"] = localizedName,
                ["isFaceDown"] = card.IsFacedown() || hidden,
                ["controller"] = card.Controller,
                ["location"] = (int)card.Location,
                ["locationText"] = WindBotLocalization.FormatLocation(card.Location, _effectiveLocale),
                ["sequence"] = card.Sequence,
                ["position"] = card.Position,
                ["type"] = hidden ? 0 : card.Type,
                ["level"] = hidden ? 0 : card.Level,
                ["rank"] = hidden ? 0 : card.Rank,
                ["linkCount"] = hidden ? 0 : card.LinkCount,
                ["attack"] = hidden ? 0 : card.Attack,
                ["defense"] = hidden ? 0 : card.Defense,
                ["disabled"] = card.IsDisabled()
            };
        }

        private string ResolveLocalizedCardName(int cardId, string fallback = null)
        {
            if (cardId <= 0)
                return WindBotLocalization.GetFacedownMonsterName(_effectiveLocale);

            if (AI?.Game != null)
                return AI.Game.ResolveCardName(cardId, fallback);

            return CardDatabase.GetLocalizedName(cardId, _effectiveLocale, fallback);
        }

        private bool HasHook(string hookName) => _subscribedHooks.Contains(hookName);

        private static string NormalizeHookName(string raw)
        {
            string cleaned = raw.Trim().Replace("_", string.Empty);
            if (!cleaned.StartsWith("On", StringComparison.OrdinalIgnoreCase))
                cleaned = "On" + cleaned;
            return cleaned;
        }

        private static string GetStringProp(JsonObject obj, string key) =>
            obj != null && obj.TryGetPropertyValue(key, out JsonNode n) && n is JsonValue v && v.TryGetValue(out string s)
                ? s
                : null;

        private static int GetIntProp(JsonObject obj, string key, int defaultValue) =>
            obj != null && obj.TryGetPropertyValue(key, out JsonNode n) && n != null
                ? TryReadInt(n, defaultValue)
                : defaultValue;

        private static bool GetBoolProp(JsonObject obj, string key, bool defaultValue) =>
            obj != null && obj.TryGetPropertyValue(key, out JsonNode n) && n != null
                ? TryReadBool(n, defaultValue)
                : defaultValue;

        private static bool TryGetHandledBool(JsonObject obj, string valueKey, out bool value)
        {
            value = false;
            if (!GetBoolProp(obj, "handled", true))
                return false;

            if (obj.TryGetPropertyValue(valueKey, out JsonNode n) && n != null)
            {
                value = TryReadBool(n, false);
                return true;
            }

            if (obj.TryGetPropertyValue("result", out JsonNode r) && r != null)
            {
                value = TryReadBool(r, false);
                return true;
            }

            return false;
        }

        private static bool TryGetHandledInt(JsonObject obj, string valueKey, out int value)
        {
            value = 0;
            if (!GetBoolProp(obj, "handled", true))
                return false;

            if (obj.TryGetPropertyValue(valueKey, out JsonNode n) && n != null)
            {
                value = TryReadInt(n, int.MinValue);
                return value != int.MinValue;
            }

            if (obj.TryGetPropertyValue("result", out JsonNode r) && r != null)
            {
                value = TryReadInt(r, int.MinValue);
                return value != int.MinValue;
            }

            return false;
        }

        private static bool TryReadBool(JsonNode node, bool fallback)
        {
            if (node is JsonValue v)
            {
                if (v.TryGetValue(out bool b))
                    return b;
                if (v.TryGetValue(out int i))
                    return i != 0;
            }
            return fallback;
        }

        private static int TryReadInt(JsonNode node, int fallback)
        {
            if (node is JsonValue v)
            {
                if (v.TryGetValue(out int i))
                    return i;
                if (v.TryGetValue(out long l))
                    return unchecked((int)l);
                if (v.TryGetValue(out double d))
                    return (int)d;
            }
            return fallback;
        }
    }
}
