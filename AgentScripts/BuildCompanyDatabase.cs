using System;
using System.Collections.Generic;
using System.IO;
using StockSim.Core.Market;
using StockSim.Data;
using UnityEditor;
using UnityEngine;

public static class BuildCompanyDatabase
{
    private const string AssetPath = "Assets/Data Sets/Companies/CompanyDatabase.asset";

    public static string Run()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));

        var db = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(AssetPath);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<CompanyDatabase>();
            AssetDatabase.CreateAsset(db, AssetPath);
        }

        const double M = 1_000_000d;
        const double B = 1_000_000_000d;
        const double T = 1_000_000_000_000d;

        var list = new List<CompanyEntry>(50)
        {
            // 1. TECHNOLOGY (2 Safe, 2 Steady, 1 Risky) — Refs: AAPL/MSFT ($3T-$5T, $330-$450), NVDA ($3.4T, $141), mid/small cloud & silicon
            new CompanyEntry("TECH_001", "Aetheris Systems Inc.", "AETH", MarketSector.Technology,
                2.85 * T, 284.50, RiskTier.Safe, 1.42,
                "Develops enterprise operating software, cloud infrastructure platforms, and productivity suites used by global corporations."),
            new CompanyEntry("TECH_002", "Vanguard Silicon Corp.", "VSIL", MarketSector.Technology,
                1.42 * T, 142.80, RiskTier.Safe, 0.71,
                "Designs high-efficiency server processors, AI accelerators, and networking chips for hyperscale data centers."),
            new CompanyEntry("TECH_003", "Cloudspire Software Group", "CLSP", MarketSector.Technology,
                38.4 * B, 118.40, RiskTier.Steady, 0.00,
                "Provides subscription cybersecurity telemetry, identity management, and automated threat response tools."),
            new CompanyEntry("TECH_004", "Beacon Robotics & Vision", "BCNR", MarketSector.Technology,
                6.7 * B, 64.25, RiskTier.Steady, 0.00,
                "Manufactures industrial machine-vision sensors and warehouse automation control software."),
            new CompanyEntry("TECH_005", "Quantum Lattice Labs", "QLLB", MarketSector.Technology,
                420 * M, 18.60, RiskTier.Risky, 0.00,
                "Early-stage photonic quantum computing startup developing specialized cryptographic co-processors."),

            // 2. HEALTHCARE (2 Safe, 2 Steady, 1 Risky) — Refs: LLY ($1T, $1000+), JNJ ($550B, $230), mid/small biotech
            new CompanyEntry("HEALTH_001", "Meridian BioPharma Corp.", "MBPH", MarketSector.Healthcare,
                510 * B, 224.60, RiskTier.Safe, 1.24,
                "Diversified pharmaceutical and medical device manufacturer producing cardiovascular drugs and surgical instruments."),
            new CompanyEntry("HEALTH_002", "Heartland Care Network", "HCAN", MarketSector.Healthcare,
                195 * B, 312.40, RiskTier.Safe, 1.56,
                "Operates managed healthcare plans, outpatient diagnostic clinics, and nationwide pharmacy benefit programs."),
            new CompanyEntry("HEALTH_003", "Veritas Diagnostics Inc.", "VRDX", MarketSector.Healthcare,
                28.5 * B, 134.90, RiskTier.Steady, 0.00,
                "Develops automated blood-chemistry analyzers and rapid point-of-care hospital testing cartridges."),
            new CompanyEntry("HEALTH_004", "Clearview Orthopedics", "CLVO", MarketSector.Healthcare,
                5.4 * B, 78.20, RiskTier.Steady, 0.00,
                "Produces titanium joint implants, spinal fixation hardware, and robotic surgical alignment tools."),
            new CompanyEntry("HEALTH_005", "HelixGene Therapeutics", "HLXG", MarketSector.Healthcare,
                680 * M, 14.75, RiskTier.Risky, 0.00,
                "Clinical-stage gene-editing biotech advancing targeted RNA therapies through Phase II oncology trials."),

            // 3. FINANCE (2 Safe, 2 Steady, 1 Risky) — Refs: BRK/JPM ($840B-$1.1T, $300-$480), regional banks & fintechs
            new CompanyEntry("FIN_001", "Liberty National Bancorp", "LNBC", MarketSector.Finance,
                640 * B, 218.50, RiskTier.Safe, 1.20,
                "Major commercial and retail banking institution offering consumer checking, treasury services, and corporate lending."),
            new CompanyEntry("FIN_002", "Keystone Assurance Holdings", "KSAH", MarketSector.Finance,
                148 * B, 164.20, RiskTier.Safe, 0.90,
                "Underwrites property, casualty, and commercial liability insurance backed by a conservative fixed-income portfolio."),
            new CompanyEntry("FIN_003", "Summit Clearing & Trust", "SMCT", MarketSector.Finance,
                24.2 * B, 92.80, RiskTier.Steady, 0.00,
                "Provides institutional asset custody, retirement plan administration, and index fund settlement infrastructure."),
            new CompanyEntry("FIN_004", "Great Plains Bank", "GPBK", MarketSector.Finance,
                4.8 * B, 46.30, RiskTier.Steady, 0.00,
                "Regional commercial bank focused on small-business lines of credit, agricultural loans, and residential mortgages."),
            new CompanyEntry("FIN_005", "PulsePay Digital Credit", "PPDC", MarketSector.Finance,
                910 * M, 23.40, RiskTier.Risky, 0.00,
                "High-growth consumer installment lender and merchant payments processor sensitive to credit-default cycles."),

            // 4. ENERGY (2 Safe, 2 Steady, 1 Risky) — Refs: XOM/CVX ($300B-$610B, $150), LNG/grid/offshore drillers
            new CompanyEntry("ENG_001", "Continental PetroCorp", "CPTC", MarketSector.Energy,
                495 * B, 148.90, RiskTier.Safe, 0.89,
                "Integrated oil and natural gas producer operating upstream fields, coastal refineries, and chemical plants."),
            new CompanyEntry("ENG_002", "GridLine Power & Gas", "GLPW", MarketSector.Energy,
                112 * B, 84.40, RiskTier.Safe, 0.52,
                "Regulated electric transmission and natural gas utility serving residential and industrial customers across twelve states."),
            new CompanyEntry("ENG_003", "GulfStream LNG Partners", "GSLN", MarketSector.Energy,
                31.6 * B, 126.50, RiskTier.Steady, 0.00,
                "Operates liquefied natural gas export terminals and high-pressure interstate pipeline networks."),
            new CompanyEntry("ENG_004", "Suncrest Utility Solar", "SCUS", MarketSector.Energy,
                7.2 * B, 54.80, RiskTier.Steady, 0.00,
                "Builds and manages utility-scale solar farms and grid-stabilizing lithium battery storage stations."),
            new CompanyEntry("ENG_005", "Frontier Shale & Geothermal", "FSHG", MarketSector.Energy,
                540 * M, 11.95, RiskTier.Risky, 0.00,
                "Independent deep-basin exploration and geothermal drilling firm with leveraged capital expansion projects."),

            // 5. AUTOMOTIVE (2 Safe, 2 Steady, 1 Risky) — Refs: GM ($55B, $52), TSLA ($1.6T, $393), suppliers & EV startups
            new CompanyEntry("AUTO_001", "Great Lakes Motors Corp.", "GLMC", MarketSector.Automotive,
                58.5 * B, 52.40, RiskTier.Safe, 0.28,
                "Legacy American manufacturer of pickup trucks, family SUVs, and commercial fleet vans with nationwide dealer financing."),
            new CompanyEntry("AUTO_002", "Ironclad Drivetrain Systems", "IDTS", MarketSector.Automotive,
                22.4 * B, 88.60, RiskTier.Safe, 0.44,
                "Tier-1 automotive supplier manufacturing transmissions, braking assemblies, and thermal management components."),
            new CompanyEntry("AUTO_003", "Apex Electric Mobility", "APEM", MarketSector.Automotive,
                410 * B, 268.00, RiskTier.Steady, 0.00,
                "Designs mass-market battery-electric sedans, autonomous driver-assistance software, and fast-charging networks."),
            new CompanyEntry("AUTO_004", "Precision Tire & Chassis", "PTCH", MarketSector.Automotive,
                4.1 * B, 39.75, RiskTier.Steady, 0.00,
                "Supplies all-season passenger tires, suspension struts, and aftermarket replacement parts across North America."),
            new CompanyEntry("AUTO_005", "VoltDrive Commercial EV", "VDEV", MarketSector.Automotive,
                290 * M, 9.40, RiskTier.Risky, 0.00,
                "Pre-scale electric delivery-van maker ramping first-generation factory assembly lines."),

            // 6. DEFENCE (2 Safe, 2 Steady, 1 Risky) — Refs: LMT ($142B, $570), mid-tier avionics & tactical drones
            new CompanyEntry("DEF_001", "Bastion Aerospace & Defense", "BSTD", MarketSector.Defence,
                138 * B, 446.20, RiskTier.Safe, 2.45,
                "Prime defense contractor building tactical fighter airframes, missile interceptors, and satellite launch systems."),
            new CompanyEntry("DEF_002", "Aegis Naval Shipyards", "AGNS", MarketSector.Defence,
                44.2 * B, 214.80, RiskTier.Safe, 1.18,
                "Constructs nuclear-powered naval vessels, radar destroyer hulls, and long-term fleet overhaul infrastructure."),
            new CompanyEntry("DEF_003", "Falcon Avionics & Radar", "FLAV", MarketSector.Defence,
                19.6 * B, 149.50, RiskTier.Steady, 0.00,
                "Designs encrypted battlefield communications, phased-array radar arrays, and electronic warfare pods."),
            new CompanyEntry("DEF_004", "ShieldArmor Tactical Corp.", "SATC", MarketSector.Defence,
                3.8 * B, 61.10, RiskTier.Steady, 0.00,
                "Manufactures armored personnel vehicle plating, night-vision optics, and ballistic protection gear."),
            new CompanyEntry("DEF_005", "SkyStrike Autonomous Drones", "SKYD", MarketSector.Defence,
                760 * M, 27.80, RiskTier.Risky, 0.00,
                "Defense-tech specialist competing for next-generation loitering munitions and autonomous reconnaissance contracts."),

            // 7. CONSUMER GOODS (2 Safe, 2 Steady, 1 Risky) — Refs: PG ($400B, $173), staples, apparel, specialty DTC
            new CompanyEntry("CONS_001", "Hearthstone Household Co.", "HSHC", MarketSector.ConsumerGoods,
                365 * B, 168.40, RiskTier.Safe, 0.92,
                "Produces everyday household cleaning products, paper goods, personal care staples, and baby essentials."),
            new CompanyEntry("CONS_002", "Prairie Valley Foods Inc.", "PVFD", MarketSector.ConsumerGoods,
                124 * B, 76.20, RiskTier.Safe, 0.44,
                "Packages pantry staples, breakfast cereals, bottled beverages, and frozen family meals distributed to grocers."),
            new CompanyEntry("CONS_003", "NorthStar Home & Hardware", "NSHW", MarketSector.ConsumerGoods,
                34.8 * B, 132.50, RiskTier.Steady, 0.00,
                "Designs and markets cordless power tools, kitchen appliances, and residential home-improvement merchandise."),
            new CompanyEntry("CONS_004", "Cascade Active Apparel", "CSAA", MarketSector.ConsumerGoods,
                8.9 * B, 58.90, RiskTier.Steady, 0.00,
                "Direct-to-consumer and retail athletic footwear, outerwear, and everyday casual clothing brand."),
            new CompanyEntry("CONS_005", "Lumina Craft Beverages", "LMCB", MarketSector.ConsumerGoods,
                260 * M, 12.30, RiskTier.Risky, 0.00,
                "Emerging functional sparkling beverage brand expanding aggressively into national supermarket chains."),

            // 8. CHEMICALS (2 Safe, 2 Steady, 1 Risky) — Refs: LIN ($225B, $488), specialty polymers, ag-chem, lithium refining
            new CompanyEntry("CHEM_001", "Atlas Industrial Gases", "ATIG", MarketSector.Chemicals,
                218 * B, 432.00, RiskTier.Safe, 2.16,
                "Supplies high-purity oxygen, nitrogen, and hydrogen via long-term contracts to hospitals, fabs, and steel mills."),
            new CompanyEntry("CHEM_002", "Monarch Coatings & Resins", "MCCR", MarketSector.Chemicals,
                46.5 * B, 114.60, RiskTier.Safe, 0.62,
                "Manufactures architectural paints, automotive clearcoats, and marine corrosion-resistant coatings."),
            new CompanyEntry("CHEM_003", "HarvestLine AgroChem Corp.", "HLAC", MarketSector.Chemicals,
                16.4 * B, 72.30, RiskTier.Steady, 0.00,
                "Produces nitrogen fertilizers, crop protection formulas, and soil micronutrients for commercial farming."),
            new CompanyEntry("CHEM_004", "PolymerTech Materials", "PLMT", MarketSector.Chemicals,
                4.9 * B, 48.15, RiskTier.Steady, 0.00,
                "Engineers lightweight medical-grade plastics, packaging films, and thermal insulation foams."),
            new CompanyEntry("CHEM_005", "PureLithium Refining Inc.", "PLRF", MarketSector.Chemicals,
                610 * M, 19.85, RiskTier.Risky, 0.00,
                "Specialty chemical processor building domestic battery-grade lithium hydroxide conversion facilities."),

            // 9. REAL ESTATE (2 Safe, 2 Steady, 1 Risky) — Refs: PLD ($120B, $127), residential REITs, data centers, commercial
            new CompanyEntry("REAL_001", "Crossroads Logistics REIT", "CRLR", MarketSector.RealEstate,
                118 * B, 124.50, RiskTier.Safe, 0.74,
                "Owns and leases modern e-commerce fulfillment warehouses and last-mile distribution hubs near major ports."),
            new CompanyEntry("REAL_002", "Sunbelt Residential Trust", "SBRT", MarketSector.RealEstate,
                42.8 * B, 186.00, RiskTier.Safe, 1.08,
                "Manages a diversified portfolio of suburban garden-style apartment communities across growing US metro regions."),
            new CompanyEntry("REAL_003", "VaultSpace Data REIT", "VSDR", MarketSector.RealEstate,
                29.4 * B, 154.20, RiskTier.Steady, 0.00,
                "Develops and leases high-power colocation server facilities to cloud providers and enterprise networks."),
            new CompanyEntry("REAL_004", "Cornerstone Retail Properties", "CSRP", MarketSector.RealEstate,
                7.6 * B, 36.40, RiskTier.Steady, 0.00,
                "Operates grocery-anchored neighborhood shopping plazas and essential-services strip centers."),
            new CompanyEntry("REAL_005", "MetroCore Urban Towers", "MCUT", MarketSector.RealEstate,
                840 * M, 16.20, RiskTier.Risky, 0.00,
                "High-leverage downtown office and mixed-use skyscraper owner navigating refinancing and occupancy shifts."),

            // 10. TELECOMMUNICATIONS (2 Safe, 2 Steady, 1 Risky) — Refs: VZ/T ($160B-$180B, $22-$44), towers, fiber, LEO sat
            new CompanyEntry("TELE_001", "United Wireless Corp.", "UWC", MarketSector.Telecommunications,
                172 * B, 42.60, RiskTier.Safe, 0.28,
                "Nationwide 5G wireless carrier and fiber-to-the-home broadband provider serving tens of millions of subscribers."),
            new CompanyEntry("TELE_002", "Horizon Fiber & Towers", "HFBT", MarketSector.Telecommunications,
                86.4 * B, 194.80, RiskTier.Safe, 1.12,
                "Owns and leases multi-tenant cellular communications towers and long-haul metro fiber conduits."),
            new CompanyEntry("TELE_003", "Pacifica Broadband Inc.", "PCBB", MarketSector.Telecommunications,
                18.2 * B, 68.40, RiskTier.Steady, 0.00,
                "Regional cable internet and business VoIP provider upgrading coaxial neighborhoods to symmetrical fiber."),
            new CompanyEntry("TELE_004", "ClearWave Spectrum Holdings", "CWSH", MarketSector.Telecommunications,
                3.4 * B, 31.90, RiskTier.Steady, 0.00,
                "Wholesale wireless spectrum lessor and rural microwave backhaul operator."),
            new CompanyEntry("TELE_005", "OrbitalLink SatCom Ltd.", "OLSC", MarketSector.Telecommunications,
                490 * M, 15.40, RiskTier.Risky, 0.00,
                "Low-earth-orbit satellite broadband constellation operator funding frequent orbital launches.")
        };

        db.SetCompanies(list);
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return Verify();
    }

    public static string Verify()
    {
        var db = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(AssetPath);
        if (db == null) return "ERROR: CompanyDatabase.asset not found at " + AssetPath;

        var companies = db.Companies;
        if (companies.Count != 50) return $"ERROR: Expected 50 companies, found {companies.Count}";

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var tickers = new HashSet<string>(StringComparer.Ordinal);
        var sectorCounts = new Dictionary<MarketSector, int>();
        var sectorTiers = new Dictionary<MarketSector, (int safe, int steady, int risky)>();

        int safeTotal = 0, steadyTotal = 0, riskyTotal = 0;

        for (int i = 0; i < companies.Count; i++)
        {
            var c = companies[i];
            if (string.IsNullOrWhiteSpace(c.CompanyId) || !ids.Add(c.CompanyId))
                return $"ERROR: Duplicate/empty CompanyId at index {i}: {c.CompanyId}";

            if (string.IsNullOrWhiteSpace(c.Ticker) || c.Ticker.Length < 3 || c.Ticker.Length > 5 || c.Ticker != c.Ticker.ToUpperInvariant() || !tickers.Add(c.Ticker))
                return $"ERROR: Invalid/duplicate Ticker at {c.CompanyId}: {c.Ticker}";

            if (c.InitialSharePrice < 1.00d)
                return $"ERROR: Price below $1.00 at {c.CompanyId}: {c.InitialSharePrice}";

            if (string.IsNullOrWhiteSpace(c.BusinessDescription))
                return $"ERROR: Empty description at {c.CompanyId}";

            if (c.RiskTier == RiskTier.Safe)
            {
                safeTotal++;
                double ratio = c.MonthlyDividendPerShare / c.InitialSharePrice;
                if (ratio < 0.0038d || ratio > 0.0072d)
                    return $"ERROR: Safe dividend out of 0.4%-0.7% band at {c.CompanyId}: ${c.MonthlyDividendPerShare} on ${c.InitialSharePrice} ({ratio:P2})";
            }
            else
            {
                if (c.RiskTier == RiskTier.Steady) steadyTotal++;
                else riskyTotal++;

                if (c.MonthlyDividendPerShare != 0.00d)
                    return $"ERROR: Non-Safe company has non-zero dividend at {c.CompanyId}";
            }

            sectorCounts.TryGetValue(c.Sector, out int sc);
            sectorCounts[c.Sector] = sc + 1;

            sectorTiers.TryGetValue(c.Sector, out var st);
            if (c.RiskTier == RiskTier.Safe) st.safe++;
            else if (c.RiskTier == RiskTier.Steady) st.steady++;
            else st.risky++;
            sectorTiers[c.Sector] = st;
        }

        if (sectorCounts.Count != 10) return $"ERROR: Expected 10 sectors, found {sectorCounts.Count}";
        foreach (var kv in sectorCounts)
        {
            if (kv.Value != 5) return $"ERROR: Sector {kv.Key} has {kv.Value} companies (expected 5)";
            var st = sectorTiers[kv.Key];
            if (st.safe != 2 || st.steady != 2 || st.risky != 1)
                return $"ERROR: Sector {kv.Key} tier split is {st.safe}/{st.steady}/{st.risky} (expected 2/2/1)";
        }

        return $"OK: Verified 50 companies across 10 sectors (Safe={safeTotal}, Steady={steadyTotal}, Risky={riskyTotal}), 50 unique IDs & tickers, all prices >= $1.00, Safe dividends 0.4%-0.7%, Steady/Risky $0.00.";
    }

    public static string ExportJson()
    {
        var db = AssetDatabase.LoadAssetAtPath<CompanyDatabase>(AssetPath);
        if (db == null) return "ERROR: CompanyDatabase.asset not found";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("[");
        for (int i = 0; i < db.Companies.Count; i++)
        {
            var c = db.Companies[i];
            string desc = (c.BusinessDescription ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
            string name = (c.CompanyName ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
            sb.Append($"  {{\"id\":\"{c.CompanyId}\",\"name\":\"{name}\",\"ticker\":\"{c.Ticker}\",\"sector\":\"{c.Sector.ToDisplayName()}\",\"marketCap\":{c.MarketCapitalizationUsd.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"size\":\"{c.DerivedSizeCategory}\",\"price\":{c.InitialSharePrice.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},\"tier\":\"{c.RiskTier}\",\"div\":{c.MonthlyDividendPerShare.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},\"desc\":\"{desc}\"}}");
            sb.AppendLine(i < db.Companies.Count - 1 ? "," : "");
        }
        sb.AppendLine("]");

        Directory.CreateDirectory("Temp");
        File.WriteAllText("Temp/companies_export.json", sb.ToString());
        return $"OK: Exported {db.Companies.Count} companies to Temp/companies_export.json";
    }
}
