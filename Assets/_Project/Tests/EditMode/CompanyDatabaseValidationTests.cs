using System;
using System.Collections.Generic;
using NUnit.Framework;
using StockSim.Core.Market;
using StockSim.Data;
using UnityEditor;

namespace StockSim.Tests.EditMode
{
    public sealed class CompanyDatabaseValidationTests
    {
        private const string AssetPath = "Assets/Data Sets/Companies/CompanyDatabase.asset";

        [Test]
        public void CompanyDatabase_Has50ValidUniqueCompaniesAndCleanHygiene()
        {
            var db = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(AssetPath);
            Assert.IsNotNull(db, "CompanyDatabase.asset missing at " + AssetPath);
            Assert.AreEqual(50, db.Companies.Count, "Expected exactly 50 companies.");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tickers = new HashSet<string>(StringComparer.Ordinal);
            var sectorCounts = new Dictionary<MarketSector, int>();

            int safeCount = 0, steadyCount = 0, riskyCount = 0;

            foreach (CompanyEntry c in db.Companies)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.CompanyId));
                Assert.IsFalse(c.CompanyId.Contains(" "), $"CompanyId contains space: {c.CompanyId}");
                Assert.IsTrue(IsAsciiOnly(c.CompanyId), $"Non-ASCII CompanyId: {c.CompanyId}");
                Assert.IsTrue(ids.Add(c.CompanyId), $"Duplicate CompanyId: {c.CompanyId}");

                Assert.IsFalse(string.IsNullOrWhiteSpace(c.CompanyName));
                Assert.IsTrue(IsAsciiOnly(c.CompanyName), $"Non-ASCII CompanyName: {c.CompanyName}");
                Assert.IsTrue(names.Add(c.CompanyName), $"Duplicate CompanyName: {c.CompanyName}");

                Assert.IsFalse(string.IsNullOrWhiteSpace(c.Ticker));
                Assert.IsTrue(c.Ticker.Length >= 3 && c.Ticker.Length <= 5, $"Invalid ticker length: {c.Ticker}");
                Assert.IsTrue(IsAsciiUppercaseLetters(c.Ticker), $"Ticker must be ASCII uppercase: {c.Ticker}");
                Assert.IsTrue(tickers.Add(c.Ticker), $"Duplicate Ticker: {c.Ticker}");

                Assert.GreaterOrEqual(c.InitialSharePrice, 1.00d);
                Assert.IsFalse(string.IsNullOrWhiteSpace(c.BusinessDescription));

                if (c.RiskTier == RiskTier.Safe)
                {
                    safeCount++;
                    double ratio = c.MonthlyDividendPerShare / c.InitialSharePrice;
                    Assert.GreaterOrEqual(ratio, 0.0038d, $"Safe dividend too low for {c.CompanyId}");
                    Assert.LessOrEqual(ratio, 0.0072d, $"Safe dividend too high for {c.CompanyId}");
                }
                else
                {
                    if (c.RiskTier == RiskTier.Steady) steadyCount++;
                    else riskyCount++;
                    Assert.AreEqual(0.00d, c.MonthlyDividendPerShare, $"Non-Safe dividend must be $0 for {c.CompanyId}");
                }

                sectorCounts.TryGetValue(c.Sector, out int sc);
                sectorCounts[c.Sector] = sc + 1;
            }

            Assert.AreEqual(10, sectorCounts.Count);
            foreach (var kv in sectorCounts)
            {
                Assert.AreEqual(5, kv.Value, $"Sector {kv.Key} should have 5 companies.");
            }
            Assert.AreEqual(20, safeCount);
            Assert.AreEqual(20, steadyCount);
            Assert.AreEqual(10, riskyCount);

            // Specific hygiene & cleanup assertions
            Assert.AreEqual("SATC", db.GetById("DEF_004")?.Ticker);
            Assert.AreEqual("CPTC", db.GetById("ENG_001")?.Ticker);
            Assert.AreEqual("Great Plains Bank", db.GetById("FIN_004")?.CompanyName);
            Assert.AreEqual("GPBK", db.GetById("FIN_004")?.Ticker);
            Assert.AreEqual("Bastion Aerospace & Defense", db.GetById("DEF_001")?.CompanyName);
            Assert.AreEqual("BSTD", db.GetById("DEF_001")?.Ticker);
            Assert.AreEqual("GLPW", db.GetById("ENG_002")?.Ticker);
            Assert.AreEqual("AGNS", db.GetById("DEF_002")?.Ticker);
            Assert.AreEqual("PLMT", db.GetById("CHEM_004")?.Ticker);
            Assert.AreEqual("HarvestLine AgroChem Corp.", db.GetById("CHEM_003")?.CompanyName);
            Assert.AreEqual("HLAC", db.GetById("CHEM_003")?.Ticker);

            Assert.IsNotNull(db.GetById("REAL_005"));
            Assert.AreEqual("AETH", db.GetById("TECH_001")?.Ticker);
            StringAssert.Contains("high-efficiency server processors, AI accelerators", db.GetById("TECH_002")?.BusinessDescription);
            Assert.AreEqual(
                "Wholesale wireless spectrum lessor and rural microwave backhaul operator.",
                db.GetById("TELE_004")?.BusinessDescription);

            // Standardized US spelling & backward-compatible parsing
            Assert.AreEqual("Defense", MarketSector.Defense.ToDisplayName());
            Assert.AreEqual("DEF", MarketSector.Defense.ToIdPrefix());
            Assert.IsTrue(MarketSectorExtensions.TryParseSector("Defence", out MarketSector parsedLegacy));
            Assert.AreEqual(MarketSector.Defense, parsedLegacy);
            Assert.IsTrue(MarketSectorExtensions.TryParseSector("Defense", out MarketSector parsedUs));
            Assert.AreEqual(MarketSector.Defense, parsedUs);
        }

        private static bool IsAsciiOnly(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < 0x20 || value[i] > 0x7E) return false;
            }
            return true;
        }

        private static bool IsAsciiUppercaseLetters(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < 'A' || value[i] > 'Z') return false;
            }
            return true;
        }
    }
}
