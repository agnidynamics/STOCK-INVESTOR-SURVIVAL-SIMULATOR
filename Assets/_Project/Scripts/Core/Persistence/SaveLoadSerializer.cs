using System;
using System.Collections.Generic;

namespace StockSim.Core.Persistence
{
    public static class SaveLoadSerializer
    {
        public static string Serialize(SaveDataDto dto, bool prettyPrint = true)
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));

            var mood = dto.FamilyMood ?? new FamilyMoodDto();
            var familyTimeUses = dto.DailyFamilyTimeUses ?? new DailyFamilyTimeUsesDto();
            var clock = dto.Clock ?? new ClockSaveDto();
            var news = dto.News ?? new NewsSchedulerSaveDto();

            var root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["schemaVersion"] = dto.SchemaVersion,
                ["daysSurvived"] = dto.DaysSurvived,
                ["availableCash"] = dto.AvailableCash,
                ["outstandingLoan"] = dto.OutstandingLoan,
                ["overdueBillAmount"] = dto.OverdueBillAmount,
                ["overdueEmiAmount"] = dto.OverdueEmiAmount,
                ["totalDividendsEarnedUsd"] = dto.TotalDividendsEarnedUsd,
                ["totalBillsPaidUsd"] = dto.TotalBillsPaidUsd,
                ["totalEmiPaidUsd"] = dto.TotalEmiPaidUsd,
                ["totalLoanPrincipalRepaidUsd"] = dto.TotalLoanPrincipalRepaidUsd,
                ["missedEmiCount"] = dto.MissedEmiCount,
                ["missedBillCount"] = dto.MissedBillCount,
                ["familyMood"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["father"] = mood.Father,
                    ["wife"] = mood.Wife,
                    ["daughter"] = mood.Daughter
                },
                ["purchasedItemIds"] = ToObjectList(dto.PurchasedItemIds),
                ["dailyFamilyTimeUses"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["father"] = familyTimeUses.Father,
                    ["wife"] = familyTimeUses.Wife,
                    ["daughter"] = familyTimeUses.Daughter
                },
                ["dailyQualityTimeUsed"] = dto.DailyQualityTimeUsed,
                ["eveningQualityTimeSlotUsed"] = dto.EveningQualityTimeSlotUsed,
                ["eveningFamilyTimeBooked"] = dto.EveningFamilyTimeBooked,
                ["eveningFamilyTimeCompletedToday"] = dto.EveningFamilyTimeCompletedToday,
                ["isMonthlyLoanPaymentDue"] = dto.IsMonthlyLoanPaymentDue,
                ["pendingLoanMinimumEmi"] = dto.PendingLoanMinimumEmi,
                ["daughterCalmUntilDay"] = dto.DaughterCalmUntilDay,
                ["daughterCalmUntilSeconds"] = dto.DaughterCalmUntilSeconds,
                ["daughterNextInterruptAtSeconds"] = dto.DaughterNextInterruptAtSeconds,
                ["usedOutingPhotoIndices"] = SerializeUsedOutingPhotos(dto.UsedOutingPhotoIndices),
                ["wifeTips"] = SerializeWifeTips(dto.WifeTips),
                ["runOutcomeState"] = dto.RunOutcomeState,
                ["defeatReason"] = dto.DefeatReason,
                ["demoMilestoneReached"] = dto.DemoMilestoneReached,
                ["rngState"] = dto.RngState ?? "0",
                ["clock"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["currentDateIso"] = clock.CurrentDateIso ?? "2025-06-02",
                    ["dayNumber"] = clock.DayNumber,
                    ["inGameSeconds"] = clock.InGameSeconds,
                    ["speedMultiplier"] = clock.SpeedMultiplier,
                    ["isPaused"] = clock.IsPaused,
                    ["marketOpenedToday"] = clock.MarketOpenedToday,
                    ["marketClosedToday"] = clock.MarketClosedToday,
                    ["nextPricingTickSeconds"] = clock.NextPricingTickSeconds,
                    ["lastRecordedHour"] = clock.LastRecordedHour
                },
                ["news"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["macroPoolIds"] = ToObjectList(news.MacroPoolIds),
                    ["morningPoolIds"] = ToObjectList(news.MorningPoolIds),
                    ["breakingPoolIds"] = ToObjectList(news.BreakingPoolIds),
                    ["morningCatalystPoolIds"] = ToObjectList(news.MorningCatalystPoolIds),
                    ["breakingCatalystPoolIds"] = ToObjectList(news.BreakingCatalystPoolIds),
                    ["currentBreakingNewsProbability"] = news.CurrentBreakingNewsProbability,
                    ["breakingNewsCountThisWeek"] = news.BreakingNewsCountThisWeek,
                    ["weeklyCompanyCatalystCount"] = news.WeeklyCompanyCatalystCount,
                    ["weeklyCompanyCatalystBudget"] = news.WeeklyCompanyCatalystBudget,
                    ["currentMorningNewsId"] = news.CurrentMorningNewsId ?? string.Empty,
                    ["currentMorningNewsIds"] = ToObjectList(news.CurrentMorningNewsIds),
                    ["triggeredBreakingNewsIds"] = ToObjectList(news.TriggeredBreakingNewsIds),
                    ["triggeredBreakingNewsSeconds"] = ToDoubleObjectList(news.TriggeredBreakingNewsSeconds),
                    ["hasScheduledBreakingToday"] = news.HasScheduledBreakingToday,
                    ["scheduledBreakingNewsId"] = news.ScheduledBreakingNewsId ?? string.Empty,
                    ["scheduledBreakingTriggerSeconds"] = news.ScheduledBreakingTriggerSeconds,
                    ["breakingTriggeredToday"] = news.BreakingTriggeredToday,
                    ["todayDisplayedNewsIds"] = ToObjectList(news.TodayDisplayedNewsIds),
                    ["lastCatalystCompanyId"] = news.LastCatalystCompanyId ?? string.Empty,
                    ["currentMorningCatalyst"] = SerializeDynamicNews(news.CurrentMorningCatalyst),
                    ["scheduledBreakingCatalyst"] = SerializeDynamicNews(news.ScheduledBreakingCatalyst),
                    ["dynamicNewsEntries"] = SerializeDynamicNewsList(news.DynamicNewsEntries)
                },
                ["companies"] = SerializeCompanies(dto.Companies),
                ["holdings"] = SerializeHoldings(dto.Holdings)
            };

            return SimpleJson.Serialize(root, prettyPrint);
        }

        public static SaveDataDto Deserialize(string json)
        {
            var root = SimpleJson.Deserialize(json) as Dictionary<string, object>;
            if (root == null)
            {
                throw new FormatException("Save JSON root must be an object.");
            }

            var dto = new SaveDataDto
            {
                SchemaVersion = GetInt(root, "schemaVersion", 1),
                DaysSurvived = GetInt(root, "daysSurvived", 0),
                AvailableCash = GetDouble(root, "availableCash", 5000.00d),
                OutstandingLoan = GetDouble(root, "outstandingLoan", 10000.00d),
                OverdueBillAmount = GetDouble(root, "overdueBillAmount", 0.0d),
                OverdueEmiAmount = GetDouble(root, "overdueEmiAmount", 0.0d),
                TotalDividendsEarnedUsd = GetDouble(root, "totalDividendsEarnedUsd", 0.0d),
                TotalBillsPaidUsd = GetDouble(root, "totalBillsPaidUsd", 0.0d),
                TotalEmiPaidUsd = GetDouble(root, "totalEmiPaidUsd", 0.0d),
                TotalLoanPrincipalRepaidUsd = GetDouble(root, "totalLoanPrincipalRepaidUsd", 0.0d),
                MissedEmiCount = GetInt(root, "missedEmiCount", 0),
                MissedBillCount = GetInt(root, "missedBillCount", 0),
                PurchasedItemIds = GetStringList(root, "purchasedItemIds"),
                DailyQualityTimeUsed = GetBool(root, "dailyQualityTimeUsed", false),
                EveningQualityTimeSlotUsed = GetBool(root, "eveningQualityTimeSlotUsed", false),
                EveningFamilyTimeBooked = GetBool(root, "eveningFamilyTimeBooked", false),
                EveningFamilyTimeCompletedToday = GetBool(root, "eveningFamilyTimeCompletedToday", false),
                IsMonthlyLoanPaymentDue = GetBool(root, "isMonthlyLoanPaymentDue", false),
                PendingLoanMinimumEmi = GetDouble(root, "pendingLoanMinimumEmi", 0.0d),
                DaughterCalmUntilDay = GetInt(root, "daughterCalmUntilDay", 0),
                DaughterCalmUntilSeconds = GetDouble(root, "daughterCalmUntilSeconds", 0.0d),
                DaughterNextInterruptAtSeconds = GetDouble(root, "daughterNextInterruptAtSeconds", -1.0d),
                UsedOutingPhotoIndices = DeserializeUsedOutingPhotos(root),
                WifeTips = TryGetDict(root, "wifeTips", out var tipDict) ? DeserializeWifeTips(tipDict) : new WifeTipSaveDto(),
                RunOutcomeState = GetInt(root, "runOutcomeState", 0),
                DefeatReason = GetInt(root, "defeatReason", 0),
                DemoMilestoneReached = GetBool(root, "demoMilestoneReached", false),
                RngState = GetString(root, "rngState", "0")
            };

            if (TryGetDict(root, "familyMood", out var moodDict))
            {
                dto.FamilyMood = new FamilyMoodDto
                {
                    Father = GetInt(moodDict, "father", 75),
                    Wife = GetInt(moodDict, "wife", 75),
                    Daughter = GetInt(moodDict, "daughter", 75)
                };
            }

            if (TryGetDict(root, "dailyFamilyTimeUses", out var usesDict))
            {
                dto.DailyFamilyTimeUses = new DailyFamilyTimeUsesDto
                {
                    Father = GetInt(usesDict, "father", 0),
                    Wife = GetInt(usesDict, "wife", 0),
                    Daughter = GetInt(usesDict, "daughter", 0)
                };
            }

            if (TryGetDict(root, "clock", out var clockDict))
            {
                dto.Clock = new ClockSaveDto
                {
                    CurrentDateIso = GetString(clockDict, "currentDateIso", "2025-06-02"),
                    DayNumber = GetInt(clockDict, "dayNumber", 1),
                    InGameSeconds = GetDouble(clockDict, "inGameSeconds", 21600.0d),
                    SpeedMultiplier = GetDouble(clockDict, "speedMultiplier", 1.0d),
                    IsPaused = GetBool(clockDict, "isPaused", false),
                    MarketOpenedToday = GetBool(clockDict, "marketOpenedToday", false),
                    MarketClosedToday = GetBool(clockDict, "marketClosedToday", false),
                    NextPricingTickSeconds = GetDouble(clockDict, "nextPricingTickSeconds", 36068.0d),
                    LastRecordedHour = GetInt(clockDict, "lastRecordedHour", 9)
                };
            }

            if (TryGetDict(root, "news", out var newsDict))
            {
                dto.News = new NewsSchedulerSaveDto
                {
                    MacroPoolIds = GetStringList(newsDict, "macroPoolIds"),
                    MorningPoolIds = GetStringList(newsDict, "morningPoolIds"),
                    BreakingPoolIds = GetStringList(newsDict, "breakingPoolIds"),
                    MorningCatalystPoolIds = GetStringList(newsDict, "morningCatalystPoolIds"),
                    BreakingCatalystPoolIds = GetStringList(newsDict, "breakingCatalystPoolIds"),
                    CurrentBreakingNewsProbability = GetDouble(newsDict, "currentBreakingNewsProbability", 0.30d),
                    BreakingNewsCountThisWeek = GetInt(newsDict, "breakingNewsCountThisWeek", 0),
                    WeeklyCompanyCatalystCount = GetInt(newsDict, "weeklyCompanyCatalystCount", 0),
                    WeeklyCompanyCatalystBudget = GetInt(newsDict, "weeklyCompanyCatalystBudget", 1),
                    CurrentMorningNewsId = GetString(newsDict, "currentMorningNewsId", string.Empty),
                    CurrentMorningNewsIds = GetStringList(newsDict, "currentMorningNewsIds"),
                    TriggeredBreakingNewsIds = GetStringList(newsDict, "triggeredBreakingNewsIds"),
                    TriggeredBreakingNewsSeconds = GetDoubleList(newsDict, "triggeredBreakingNewsSeconds"),
                    HasScheduledBreakingToday = GetBool(newsDict, "hasScheduledBreakingToday", false),
                    ScheduledBreakingNewsId = GetString(newsDict, "scheduledBreakingNewsId", string.Empty),
                    ScheduledBreakingTriggerSeconds = GetDouble(newsDict, "scheduledBreakingTriggerSeconds", -1.0d),
                    BreakingTriggeredToday = GetBool(newsDict, "breakingTriggeredToday", false),
                    TodayDisplayedNewsIds = GetStringList(newsDict, "todayDisplayedNewsIds"),
                    LastCatalystCompanyId = GetString(newsDict, "lastCatalystCompanyId", string.Empty),
                    CurrentMorningCatalyst = TryGetDict(newsDict, "currentMorningCatalyst", out var mcDict) ? DeserializeDynamicNews(mcDict) : null,
                    ScheduledBreakingCatalyst = TryGetDict(newsDict, "scheduledBreakingCatalyst", out var bcDict) ? DeserializeDynamicNews(bcDict) : null,
                    DynamicNewsEntries = DeserializeDynamicNewsList(newsDict, "dynamicNewsEntries")
                };
            }

            dto.Companies = DeserializeCompanies(root);
            dto.Holdings = DeserializeHoldings(root);

            return dto;
        }

        private static List<object> SerializeCompanies(List<CompanySaveDto> companies)
        {
            var list = new List<object>();
            if (companies == null) return list;

            for (int i = 0; i < companies.Count; i++)
            {
                CompanySaveDto c = companies[i];
                var hourly = new List<object>();
                if (c.TodayHourlyPoints != null)
                {
                    for (int j = 0; j < c.TodayHourlyPoints.Count; j++)
                    {
                        hourly.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["hour"] = c.TodayHourlyPoints[j].Hour,
                            ["price"] = c.TodayHourlyPoints[j].Price
                        });
                    }
                }

                var intraday = new List<object>();
                if (c.TodayIntradayPoints != null)
                {
                    for (int j = 0; j < c.TodayIntradayPoints.Count; j++)
                    {
                        intraday.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["inGameSeconds"] = c.TodayIntradayPoints[j].InGameSeconds,
                            ["price"] = c.TodayIntradayPoints[j].Price
                        });
                    }
                }

                var daily = new List<object>();
                if (c.DailyClosingHistory != null)
                {
                    for (int j = 0; j < c.DailyClosingHistory.Count; j++)
                    {
                        daily.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["dayNumber"] = c.DailyClosingHistory[j].DayNumber,
                            ["dateIso"] = c.DailyClosingHistory[j].DateIso ?? string.Empty,
                            ["closePrice"] = c.DailyClosingHistory[j].ClosePrice
                        });
                    }
                }

                list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["companyId"] = c.CompanyId ?? string.Empty,
                    ["previousClose"] = c.PreviousClose,
                    ["openPrice"] = c.OpenPrice,
                    ["currentPrice"] = c.CurrentPrice,
                    ["targetPrice"] = c.TargetPrice,
                    ["affectedByMorningNews"] = c.AffectedByMorningNews,
                    ["morningFadeOccurred"] = c.MorningFadeOccurred,
                    ["hasNewsImpactToday"] = c.HasNewsImpactToday,
                    ["accumulatedNewsTargetImpact"] = c.AccumulatedNewsTargetImpact,
                    ["hasCatalystOverrideToday"] = c.HasCatalystOverrideToday,
                    ["activeCatalystClamp"] = c.ActiveCatalystClamp,
                    ["pendingFollowThroughImpact"] = c.PendingFollowThroughImpact,
                    ["chartArchetype"] = c.ChartArchetype,
                    ["historicalNewsBlurbs"] = ToObjectList(c.HistoricalNewsBlurbs),
                    ["todayHourlyPoints"] = hourly,
                    ["todayIntradayPoints"] = intraday,
                    ["dailyClosingHistory"] = daily
                });
            }

            return list;
        }

        private static List<object> SerializeHoldings(List<HoldingSaveDto> holdings)
        {
            var list = new List<object>();
            if (holdings == null) return list;

            for (int i = 0; i < holdings.Count; i++)
            {
                HoldingSaveDto h = holdings[i];
                list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["companyId"] = h.CompanyId ?? string.Empty,
                    ["sharesOwned"] = h.SharesOwned,
                    ["averagePurchasePrice"] = h.AveragePurchasePrice,
                    ["remainingCostBasis"] = h.RemainingCostBasis,
                    ["stopLossPrice"] = h.StopLossPrice
                });
            }

            return list;
        }

        private static List<CompanySaveDto> DeserializeCompanies(Dictionary<string, object> root)
        {
            var result = new List<CompanySaveDto>();
            if (!TryGetList(root, "companies", out var list)) return result;

            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is Dictionary<string, object> d)) continue;
                var c = new CompanySaveDto
                {
                    CompanyId = GetString(d, "companyId", string.Empty),
                    PreviousClose = GetDouble(d, "previousClose", 1.00d),
                    OpenPrice = GetDouble(d, "openPrice", 1.00d),
                    CurrentPrice = GetDouble(d, "currentPrice", 1.00d),
                    TargetPrice = GetDouble(d, "targetPrice", 1.00d),
                    AffectedByMorningNews = GetBool(d, "affectedByMorningNews", false),
                    MorningFadeOccurred = GetBool(d, "morningFadeOccurred", false),
                    HasNewsImpactToday = GetBool(d, "hasNewsImpactToday", false),
                    AccumulatedNewsTargetImpact = GetDouble(d, "accumulatedNewsTargetImpact", 0.0d),
                    HasCatalystOverrideToday = GetBool(d, "hasCatalystOverrideToday", false),
                    ActiveCatalystClamp = GetDouble(d, "activeCatalystClamp", 0.0d),
                    PendingFollowThroughImpact = GetDouble(d, "pendingFollowThroughImpact", 0.0d),
                    ChartArchetype = GetInt(d, "chartArchetype", 0),
                    HistoricalNewsBlurbs = GetStringList(d, "historicalNewsBlurbs")
                };

                if (TryGetList(d, "todayHourlyPoints", out var hourly))
                {
                    for (int j = 0; j < hourly.Count; j++)
                    {
                        if (!(hourly[j] is Dictionary<string, object> hp)) continue;
                        c.TodayHourlyPoints.Add(new HourlyPointSaveDto
                        {
                            Hour = GetInt(hp, "hour", 10),
                            Price = GetDouble(hp, "price", 1.00d)
                        });
                    }
                }

                if (TryGetList(d, "todayIntradayPoints", out var intraday))
                {
                    for (int j = 0; j < intraday.Count; j++)
                    {
                        if (!(intraday[j] is Dictionary<string, object> ip)) continue;
                        c.TodayIntradayPoints.Add(new IntradayPointSaveDto
                        {
                            InGameSeconds = GetDouble(ip, "inGameSeconds", 36000.0d),
                            Price = GetDouble(ip, "price", 1.00d)
                        });
                    }
                }

                if (TryGetList(d, "dailyClosingHistory", out var daily))
                {
                    for (int j = 0; j < daily.Count; j++)
                    {
                        if (!(daily[j] is Dictionary<string, object> dc)) continue;
                        c.DailyClosingHistory.Add(new DailyCloseSaveDto
                        {
                            DayNumber = GetInt(dc, "dayNumber", 1),
                            DateIso = GetString(dc, "dateIso", string.Empty),
                            ClosePrice = GetDouble(dc, "closePrice", 1.00d)
                        });
                    }
                }

                result.Add(c);
            }

            return result;
        }

        private static List<HoldingSaveDto> DeserializeHoldings(Dictionary<string, object> root)
        {
            var result = new List<HoldingSaveDto>();
            if (!TryGetList(root, "holdings", out var list)) return result;

            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i] is Dictionary<string, object> d)) continue;
                result.Add(new HoldingSaveDto
                {
                    CompanyId = GetString(d, "companyId", string.Empty),
                    SharesOwned = GetInt(d, "sharesOwned", 0),
                    AveragePurchasePrice = GetDouble(d, "averagePurchasePrice", 0.0d),
                    RemainingCostBasis = GetDouble(d, "remainingCostBasis", 0.0d),
                    StopLossPrice = GetDouble(d, "stopLossPrice", 0.0d)
                });
            }

            return result;
        }

        private static Dictionary<string, object> SerializeDynamicNews(DynamicNewsSaveDto d)
        {
            if (d == null) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["newsId"] = d.NewsId ?? string.Empty,
                ["headline"] = d.Headline ?? string.Empty,
                ["body"] = d.Body ?? string.Empty,
                ["newsType"] = d.NewsType,
                ["catalystType"] = d.CatalystType,
                ["targetCompanyId"] = d.TargetCompanyId ?? string.Empty,
                ["targetCompanyName"] = d.TargetCompanyName ?? string.Empty,
                ["targetTicker"] = d.TargetTicker ?? string.Empty,
                ["targetSector"] = d.TargetSector,
                ["dealValueUsd"] = d.DealValueUsd,
                ["isPositiveCatalyst"] = d.IsPositiveCatalyst,
                ["isExtremeCatalyst"] = d.IsExtremeCatalyst
            };
        }

        private static DynamicNewsSaveDto DeserializeDynamicNews(Dictionary<string, object> d)
        {
            if (d == null) return null;
            return new DynamicNewsSaveDto
            {
                NewsId = GetString(d, "newsId", string.Empty),
                Headline = GetString(d, "headline", string.Empty),
                Body = GetString(d, "body", string.Empty),
                NewsType = GetInt(d, "newsType", 0),
                CatalystType = GetInt(d, "catalystType", 0),
                TargetCompanyId = GetString(d, "targetCompanyId", string.Empty),
                TargetCompanyName = GetString(d, "targetCompanyName", string.Empty),
                TargetTicker = GetString(d, "targetTicker", string.Empty),
                TargetSector = GetInt(d, "targetSector", 0),
                DealValueUsd = GetDouble(d, "dealValueUsd", 0.0d),
                IsPositiveCatalyst = GetBool(d, "isPositiveCatalyst", true),
                IsExtremeCatalyst = GetBool(d, "isExtremeCatalyst", false)
            };
        }

        private static Dictionary<string, object> SerializeUsedOutingPhotos(Dictionary<int, List<int>> source)
        {
            var dict = new Dictionary<string, object>(StringComparer.Ordinal);
            if (source == null) return dict;
            foreach (var kv in source)
            {
                var list = new List<object>();
                if (kv.Value != null)
                {
                    for (int i = 0; i < kv.Value.Count; i++) list.Add(kv.Value[i]);
                }
                dict[kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)] = list;
            }
            return dict;
        }

        private static Dictionary<int, List<int>> DeserializeUsedOutingPhotos(Dictionary<string, object> root)
        {
            var result = new Dictionary<int, List<int>>();
            if (!TryGetDict(root, "usedOutingPhotoIndices", out var dict)) return result;
            foreach (var kv in dict)
            {
                if (!int.TryParse(kv.Key, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int key)) continue;
                var list = new List<int>();
                if (kv.Value is List<object> rawList)
                {
                    for (int i = 0; i < rawList.Count; i++)
                    {
                        if (rawList[i] is double d) list.Add((int)Math.Round(d));
                    }
                }
                result[key] = list;
            }
            return result;
        }

        private static Dictionary<string, object> SerializeWifeTips(WifeTipSaveDto tips)
        {
            var t = tips ?? new WifeTipSaveDto();
            Dictionary<string, object> activeObj = null;
            if (t.ActiveTip != null)
            {
                activeObj = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["companyId"] = t.ActiveTip.CompanyId ?? string.Empty,
                    ["companyName"] = t.ActiveTip.CompanyName ?? string.Empty,
                    ["ticker"] = t.ActiveTip.Ticker ?? string.Empty,
                    ["triggerSeconds"] = t.ActiveTip.TriggerSeconds,
                    ["hasTriggered"] = t.ActiveTip.HasTriggered,
                    ["entryPrice"] = t.ActiveTip.EntryPrice,
                    ["targetGainUsd"] = t.ActiveTip.TargetGainUsd,
                    ["climbDurationSeconds"] = t.ActiveTip.ClimbDurationSeconds,
                    ["peakHoldSeconds"] = t.ActiveTip.PeakHoldSeconds,
                    ["fadeDurationSeconds"] = t.ActiveTip.FadeDurationSeconds,
                    ["spokenMessage"] = t.ActiveTip.SpokenMessage ?? string.Empty
                };
            }

            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["onboardingTipTriggered"] = t.OnboardingTipTriggered,
                ["onboardingScheduledTradingDay"] = t.OnboardingScheduledTradingDay,
                ["tradingDaysElapsed"] = t.TradingDaysElapsed,
                ["cooldownTradingDaysRemaining"] = t.CooldownTradingDaysRemaining,
                ["tipRngState"] = t.TipRngState ?? "0",
                ["activeTip"] = activeObj
            };
        }

        private static WifeTipSaveDto DeserializeWifeTips(Dictionary<string, object> d)
        {
            var dto = new WifeTipSaveDto
            {
                OnboardingTipTriggered = GetBool(d, "onboardingTipTriggered", false),
                OnboardingScheduledTradingDay = GetInt(d, "onboardingScheduledTradingDay", 1),
                TradingDaysElapsed = GetInt(d, "tradingDaysElapsed", 0),
                CooldownTradingDaysRemaining = GetInt(d, "cooldownTradingDaysRemaining", 0),
                TipRngState = GetString(d, "tipRngState", "0")
            };

            if (TryGetDict(d, "activeTip", out var a))
            {
                dto.ActiveTip = new ActiveSpikeAndFadeTipSaveDto
                {
                    CompanyId = GetString(a, "companyId", string.Empty),
                    CompanyName = GetString(a, "companyName", string.Empty),
                    Ticker = GetString(a, "ticker", string.Empty),
                    TriggerSeconds = GetDouble(a, "triggerSeconds", -1.0d),
                    HasTriggered = GetBool(a, "hasTriggered", false),
                    EntryPrice = GetDouble(a, "entryPrice", 0.0d),
                    TargetGainUsd = GetDouble(a, "targetGainUsd", 3.10d),
                    ClimbDurationSeconds = GetDouble(a, "climbDurationSeconds", 4500.0d),
                    PeakHoldSeconds = GetDouble(a, "peakHoldSeconds", 900.0d),
                    FadeDurationSeconds = GetDouble(a, "fadeDurationSeconds", 4500.0d),
                    SpokenMessage = GetString(a, "spokenMessage", string.Empty)
                };
            }

            return dto;
        }

        private static List<object> SerializeDynamicNewsList(List<DynamicNewsSaveDto> entries)
        {
            var list = new List<object>();
            if (entries == null) return list;
            for (int i = 0; i < entries.Count; i++)
            {
                var serialized = SerializeDynamicNews(entries[i]);
                if (serialized != null) list.Add(serialized);
            }
            return list;
        }

        private static List<DynamicNewsSaveDto> DeserializeDynamicNewsList(Dictionary<string, object> dict, string key)
        {
            var result = new List<DynamicNewsSaveDto>();
            if (!TryGetList(dict, key, out var raw)) return result;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i] is Dictionary<string, object> item)
                {
                    var dto = DeserializeDynamicNews(item);
                    if (dto != null) result.Add(dto);
                }
            }
            return result;
        }

        private static List<object> ToDoubleObjectList(List<double> source)
        {
            var list = new List<object>();
            if (source == null) return list;
            for (int i = 0; i < source.Count; i++) list.Add(source[i]);
            return list;
        }

        private static List<double> GetDoubleList(Dictionary<string, object> dict, string key)
        {
            var result = new List<double>();
            if (!TryGetList(dict, key, out var raw)) return result;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i] is double d) result.Add(d);
            }
            return result;
        }

        private static List<object> ToObjectList(List<string> source)
        {
            var list = new List<object>();
            if (source == null) return list;
            for (int i = 0; i < source.Count; i++)
            {
                list.Add(source[i] ?? string.Empty);
            }
            return list;
        }

        private static bool TryGetDict(Dictionary<string, object> parent, string key, out Dictionary<string, object> value)
        {
            if (parent.TryGetValue(key, out object obj) && obj is Dictionary<string, object> dict)
            {
                value = dict;
                return true;
            }
            value = null;
            return false;
        }

        private static bool TryGetList(Dictionary<string, object> parent, string key, out List<object> value)
        {
            if (parent.TryGetValue(key, out object obj) && obj is List<object> list)
            {
                value = list;
                return true;
            }
            value = null;
            return false;
        }

        private static string GetString(Dictionary<string, object> dict, string key, string fallback)
        {
            return dict.TryGetValue(key, out object obj) && obj is string s ? s : fallback;
        }

        private static double GetDouble(Dictionary<string, object> dict, string key, double fallback)
        {
            return dict.TryGetValue(key, out object obj) && obj is double d ? d : fallback;
        }

        private static int GetInt(Dictionary<string, object> dict, string key, int fallback)
        {
            return dict.TryGetValue(key, out object obj) && obj is double d ? (int)Math.Round(d) : fallback;
        }

        private static bool GetBool(Dictionary<string, object> dict, string key, bool fallback)
        {
            return dict.TryGetValue(key, out object obj) && obj is bool b ? b : fallback;
        }

        private static List<string> GetStringList(Dictionary<string, object> dict, string key)
        {
            var result = new List<string>();
            if (!TryGetList(dict, key, out var list)) return result;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is string s) result.Add(s);
            }
            return result;
        }
    }
}
