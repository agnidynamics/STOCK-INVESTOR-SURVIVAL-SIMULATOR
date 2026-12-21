using System;
using System.Collections.Generic;
using NUnit.Framework;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Data;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class NewsDatabaseValidationTests
    {
        private const string NewsAssetPath = "Assets/Data Sets/News/NewsDatabase.asset";
        private const string BalanceAssetPath = "Assets/Data Sets/Other/MarketBalanceConfig.asset";

        [Test]
        public void NewsDatabase_MeetsContentTargets_SectorBalance_AndCleanAscii()
        {
            var db = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
            Assert.IsNotNull(db, "NewsDatabase.asset missing at " + NewsAssetPath);

            Assert.GreaterOrEqual(db.MorningNews.Count, 40, "Expected at least 40 Morning News entries.");
            Assert.GreaterOrEqual(db.BreakingNews.Count, 25, "Expected at least 25 Breaking News entries.");

            var allIds = new HashSet<string>(StringComparer.Ordinal);
            ValidatePool(db.MorningNews, NewsType.Morning, allIds, minMultiSectorOpposing: 8);
            ValidatePool(db.BreakingNews, NewsType.Breaking, allIds, minMultiSectorOpposing: 4);

            Assert.GreaterOrEqual(db.CatalystTemplates.Count, 12, "Expected at least 12 Layer B catalyst templates.");
            foreach (var c in db.CatalystTemplates)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.TemplateId));
                Assert.IsTrue(IsAsciiOnly(c.HeadlineTemplate), $"Non-ASCII catalyst headline: {c.TemplateId}");
                Assert.IsTrue(IsAsciiOnly(c.BodyTemplate), $"Non-ASCII catalyst body: {c.TemplateId}");
                Assert.IsFalse(c.HeadlineTemplate.Contains("%"), $"Catalyst headline spoiler: {c.TemplateId}");
                Assert.IsFalse(c.BodyTemplate.Contains("%"), $"Catalyst body spoiler: {c.TemplateId}");
            }
        }

        [Test]
        public void MarketBalanceConfig_MatchesSddV12Defaults()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);
            Assert.IsNotNull(cfg, "MarketBalanceConfig.asset missing at " + BalanceAssetPath);

            Assert.AreEqual(0.015d, cfg.SafeTier.normalDailyRange, 1e-9);
            Assert.AreEqual(0.80d, cfg.SafeTier.newsMultiplier, 1e-9);
            Assert.AreEqual(0.04d, cfg.SafeTier.maxClamp, 1e-9);
            Assert.AreEqual(0.004d, cfg.SafeTier.intradayNoiseFactor, 1e-9);

            Assert.AreEqual(0.030d, cfg.SteadyTier.normalDailyRange, 1e-9);
            Assert.AreEqual(1.00d, cfg.SteadyTier.newsMultiplier, 1e-9);
            Assert.AreEqual(0.06d, cfg.SteadyTier.maxClamp, 1e-9);
            Assert.AreEqual(0.008d, cfg.SteadyTier.intradayNoiseFactor, 1e-9);

            Assert.AreEqual(0.070d, cfg.RiskyTier.normalDailyRange, 1e-9);
            Assert.AreEqual(1.50d, cfg.RiskyTier.newsMultiplier, 1e-9);
            Assert.AreEqual(0.10d, cfg.RiskyTier.maxClamp, 1e-9);
            Assert.AreEqual(0.015d, cfg.RiskyTier.intradayNoiseFactor, 1e-9);

            Assert.AreEqual(0.02d, cfg.MorningNewsBaseMin, 1e-9);
            Assert.AreEqual(0.03d, cfg.MorningNewsBaseMax, 1e-9);
            Assert.AreEqual(0.02d, cfg.BreakingNewsBaseMin, 1e-9);
            Assert.AreEqual(0.05d, cfg.BreakingNewsBaseMax, 1e-9);
            Assert.AreEqual(0.20d, cfg.FadeProbability, 1e-9);
            Assert.AreEqual(0.50d, cfg.FadeReversalFactor, 1e-9);
            Assert.AreEqual(0.35d, cfg.GapRatioMin, 1e-9);
            Assert.AreEqual(0.55d, cfg.GapRatioMax, 1e-9);
            Assert.AreEqual(0.30d, cfg.FadeOpenGapRatio, 1e-9);

            Assert.AreEqual(0.30d, cfg.BreakingProbStart, 1e-9);
            Assert.AreEqual(0.20d, cfg.BreakingProbStep, 1e-9);
            Assert.AreEqual(1.00d, cfg.BreakingProbMax, 1e-9);
            Assert.AreEqual(1, cfg.MaxBreakingNewsPerDay);
            Assert.AreEqual(3, cfg.MaxBreakingNewsPerWeek);
            Assert.AreEqual(68.0d, cfg.BaseTimeScale, 1e-6);
            Assert.AreEqual(68.0d, cfg.InGameSecondsPerTick, 1e-6);
        }

        private static void ValidatePool(
            IReadOnlyList<NewsEntry> entries,
            NewsType expectedType,
            HashSet<string> allIds,
            int minMultiSectorOpposing)
        {
            var posCoverage = new Dictionary<MarketSector, int>();
            var negCoverage = new Dictionary<MarketSector, int>();
            foreach (MarketSector s in Enum.GetValues(typeof(MarketSector)))
            {
                posCoverage[s] = 0;
                negCoverage[s] = 0;
            }

            int multiOpposing = 0;

            foreach (NewsEntry e in entries)
            {
                Assert.IsNotNull(e);
                Assert.AreEqual(expectedType, e.NewsType, $"NewsType mismatch on {e.NewsId}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.NewsId));
                Assert.IsTrue(IsAsciiOnly(e.NewsId), $"Non-ASCII NewsId: {e.NewsId}");
                Assert.IsTrue(allIds.Add(e.NewsId), $"Duplicate NewsId: {e.NewsId}");

                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Headline), $"Empty headline on {e.NewsId}");
                Assert.IsTrue(IsAsciiOnly(e.Headline), $"Non-ASCII headline on {e.NewsId}: {e.Headline}");

                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Body), $"Empty body on {e.NewsId}");
                Assert.IsTrue(IsAsciiOnly(e.Body), $"Non-ASCII body on {e.NewsId}");

                Assert.Greater(e.PositiveSectors.Count + e.NegativeSectors.Count, 0,
                    $"News {e.NewsId} must affect at least one sector.");

                var seenInEntry = new HashSet<MarketSector>();
                foreach (MarketSector s in e.PositiveSectors)
                {
                    Assert.IsTrue(seenInEntry.Add(s), $"Duplicate/overlapping sector {s} in {e.NewsId}");
                    posCoverage[s]++;
                }
                foreach (MarketSector s in e.NegativeSectors)
                {
                    Assert.IsTrue(seenInEntry.Add(s), $"Duplicate/overlapping sector {s} in {e.NewsId}");
                    negCoverage[s]++;
                }

                if (e.PositiveSectors.Count > 0 && e.NegativeSectors.Count > 0)
                {
                    multiOpposing++;
                }
            }

            Assert.GreaterOrEqual(multiOpposing, minMultiSectorOpposing,
                $"Expected at least {minMultiSectorOpposing} multi-sector opposing {expectedType} events.");

            foreach (MarketSector s in Enum.GetValues(typeof(MarketSector)))
            {
                Assert.GreaterOrEqual(posCoverage[s], 1, $"{expectedType} missing positive coverage for sector {s}");
                Assert.GreaterOrEqual(negCoverage[s], 1, $"{expectedType} missing negative coverage for sector {s}");
            }
        }

        private static bool IsAsciiOnly(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < 0x20 || value[i] > 0x7E) return false;
            }
            return true;
        }
    }
}
