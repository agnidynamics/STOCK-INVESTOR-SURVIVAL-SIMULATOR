using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using StockSim.Core.News;
using StockSim.Data;
using UnityEditor;
using UnityEngine;

public static class BuildMarketDataAssets
{
    private const string BalanceAssetPath = "Assets/Data Sets/Other/MarketBalanceConfig.asset";
    private const string NewsAssetPath = "Assets/Data Sets/News/NewsDatabase.asset";

    public static void Run()
    {
        BuildBalanceConfig();
        BuildNewsDatabase();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void BuildBalanceConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<MarketBalanceConfig>(BalanceAssetPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<MarketBalanceConfig>();
            config.ApplySddDefaults();
            AssetDatabase.CreateAsset(config, BalanceAssetPath);
        }
        else
        {
            config.ApplySddDefaults();
            EditorUtility.SetDirty(config);
        }
        Debug.Log($"[BuildMarketDataAssets] Saved {BalanceAssetPath}");
    }

    private static void BuildNewsDatabase()
    {
        var db = AssetDatabase.LoadAssetAtPath<NewsDatabase>(NewsAssetPath);
        bool isNew = db == null;
        if (isNew)
        {
            db = ScriptableObject.CreateInstance<NewsDatabase>();
        }

        var morning = new List<NewsEntry>
        {
            // Technology (+ / -)
            M("MORN_001",
                "Enterprise Cloud Spending Accelerates Across US Data Centers",
                "Quarterly procurement surveys show Fortune 500 IT budgets rising sharply for server upgrades, cloud storage, and enterprise software renewals.",
                new[] { MarketSector.Technology }, null),
            M("MORN_002",
                "Semiconductor Export Licensing Delays Weigh on Chipmakers",
                "Updated federal compliance reviews have slowed overseas shipments of advanced processors and networking silicon heading into the new quarter.",
                null, new[] { MarketSector.Technology }),
            M("MORN_003",
                "AI Infrastructure Tax Credit Clears Senate Committee",
                "Lawmakers advanced targeted depreciation incentives for domestic computing clusters and fiber backbone expansion, boosting sentiment for tech and telecom.",
                new[] { MarketSector.Technology, MarketSector.Telecommunications }, null),

            // Healthcare (+ / -)
            M("MORN_004",
                "FDA Fast-Tracks Next-Generation Outpatient Diagnostic Systems",
                "Streamlined clearance pathways are expected to shorten commercialization timelines for hospital equipment makers and clinical labs nationwide.",
                new[] { MarketSector.Healthcare }, null),
            M("MORN_005",
                "Federal Reimbursement Cuts Trim Hospital Margin Forecasts",
                "Newly published outpatient billing schedules project lower annual payment growth across diagnostic imaging and specialty surgical centers.",
                null, new[] { MarketSector.Healthcare }),
            M("MORN_006",
                "Biomedical Patent Expansion Lifts Pharma and Specialty Chem Suppliers",
                "Stronger exclusivity protections are encouraging higher R&D commitments from drugmakers and the specialty chemical labs supplying active ingredients.",
                new[] { MarketSector.Healthcare, MarketSector.Chemicals }, null),

            // Finance (+ / -)
            M("MORN_007",
                "Regional Bank Lending Margins Widen on Steady Loan Demand",
                "Commercial borrowers reported healthy credit availability while net interest spreads strengthened across mid-sized and national deposit institutions.",
                new[] { MarketSector.Finance }, null),
            M("MORN_008",
                "Regulators Propose Higher Capital Buffer Rules for US Lenders",
                "Draft reserve standards would require large and regional banks to retain more tier-one equity, pressuring near-term lending capacity and return targets.",
                null, new[] { MarketSector.Finance }),

            // Energy (+ / -)
            M("MORN_009",
                "US Crude Inventories Draw Down Ahead of Peak Summer Travel",
                "Weekly energy storage reports showed sharper-than-expected gasoline and distillate declines, lifting refining margins and upstream producer outlooks.",
                new[] { MarketSector.Energy }, null),
            M("MORN_010",
                "Mild Weather Forecast Pushes Natural Gas Futures Lower",
                "Updated seasonal temperature models point to reduced utility heating and cooling demand, trimming wholesale price expectations for energy producers.",
                null, new[] { MarketSector.Energy }),

            // Automotive (+ / -)
            M("MORN_011",
                "US Light Vehicle Sales Beat Consensus on Fleet Refresh Orders",
                "Commercial delivery operators and rental fleets accelerated orders for new crossovers and light trucks, lifting dealer inventories and assembly run rates.",
                new[] { MarketSector.Automotive }, null),
            M("MORN_012",
                "Rising Auto Loan Delinquencies Cool Showroom Traffic",
                "Credit bureau data revealed higher late-payment rates among subprime buyers, prompting lenders to tighten financing terms for new vehicle purchases.",
                null, new[] { MarketSector.Automotive }),

            // Defence (+ / -)
            M("MORN_013",
                "Pentagon Releases Multi-Year Radar and Airframe Modernization Plan",
                "Updated procurement blueprints outline expanded domestic spending on naval vessels, tactical vehicles, and encrypted satellite command networks.",
                new[] { MarketSector.Defence }, null),
            M("MORN_014",
                "Defense Appropriations Bill Stalls Over Program Audits",
                "Extended committee hearings have delayed final authorization on several major hardware contracts, creating near-term backlog uncertainty for contractors.",
                null, new[] { MarketSector.Defence }),

            // Consumer Goods (+ / -)
            M("MORN_015",
                "Household Retail Spending Climbs on Strong Wage Growth",
                "Commerce Department data showed resilient demand for packaged foods, home staples, and personal care items across suburban and urban markets.",
                new[] { MarketSector.ConsumerGoods }, null),
            M("MORN_016",
                "Freight and Packaging Inflation Squeezes Retail Margins",
                "Consumer brands flagged higher corrugated box and distribution expenses that may be difficult to pass along to price-sensitive shoppers.",
                null, new[] { MarketSector.ConsumerGoods }),

            // Chemicals (+ / -)
            M("MORN_017",
                "Industrial Coating and Fertilizer Orders Rebound in Midwest",
                "Agricultural co-ops and manufacturing plants increased forward bookings for crop nutrients, industrial adhesives, and specialty polymers.",
                new[] { MarketSector.Chemicals }, null),
            M("MORN_018",
                "EPA Tightens Wastewater Rules for Chemical Processing Plants",
                "New environmental compliance mandates are expected to raise retrofitting and disposal expenses across bulk chemical and polymer facilities.",
                null, new[] { MarketSector.Chemicals }),

            // Real Estate (+ / -)
            M("MORN_019",
                "Sunbelt Commercial Occupancy Hits Five-Year High",
                "Logistics hubs, medical offices, and multifamily communities reported sustained leasing velocity and firm renewal rents heading into mid-year.",
                new[] { MarketSector.RealEstate }, null),
            M("MORN_020",
                "Higher Mortgage Rates Slow US Existing Home Closings",
                "Thirty-year fixed borrowing costs edged higher this week, dampening residential buyer applications and extending average property listing times.",
                null, new[] { MarketSector.RealEstate }),

            // Telecommunications (+ / -)
            M("MORN_021",
                "Rural Broadband Grant Awards Accelerate Fiber Buildouts",
                "State telecommunications offices finalized funding disbursements aimed at expanding high-speed fiber and wireless tower coverage in underserved counties.",
                new[] { MarketSector.Telecommunications }, null),
            M("MORN_022",
                "Wireless Price War Compresses Carrier Subscriber Margins",
                "Aggressive unlimited-plan promotions across national networks have raised customer acquisition costs while capping average revenue per user.",
                null, new[] { MarketSector.Telecommunications }),

            // Multi-sector opposing events (positive for >=1, negative for >=1)
            M("MORN_023",
                "Crude Oil Rally Boosts Energy Producers but Raises Auto Costs",
                "Tight global supply lifted benchmark oil prices, brightening upstream cash flows while pushing up fuel expenses and cooling SUV showroom demand.",
                new[] { MarketSector.Energy }, new[] { MarketSector.Automotive }),
            M("MORN_024",
                "Fed Signals Higher-for-Longer Rates, Helping Banks but Hurting REITs",
                "Firm inflation readings kept benchmark rate expectations elevated, bolstering bank net interest income while pressuring leveraged property valuations.",
                new[] { MarketSector.Finance }, new[] { MarketSector.RealEstate }),
            M("MORN_025",
                "Sharp Drop in Feedstock Oil Lifts Chemicals and Consumer Margins",
                "Lower hydrocarbon input costs are improving profitability for polymer makers and packaged goods firms even as oilfield revenues soften.",
                new[] { MarketSector.Chemicals, MarketSector.ConsumerGoods }, new[] { MarketSector.Energy }),
            M("MORN_026",
                "Federal Budget Reallocates Infrastructure Funds to Defense Hardware",
                "Appropriators shifted discretionary spending toward aerospace and naval security contracts while delaying commercial broadband modernization grants.",
                new[] { MarketSector.Defence }, new[] { MarketSector.Telecommunications }),
            M("MORN_027",
                "Remote Work Surge Fuels Cloud Software While Emptying Office Towers",
                "Enterprise hybrid-work policies continue driving software and collaboration demand, but central business district landlords face higher vacancy rates.",
                new[] { MarketSector.Technology }, new[] { MarketSector.RealEstate }),
            M("MORN_028",
                "Lower Interest Rate Outlook Revives Housing and Auto Financing",
                "Bond yields retreated after softer payroll data, improving affordability for homebuyers and car shoppers while narrowing bank lending spreads.",
                new[] { MarketSector.RealEstate, MarketSector.Automotive }, new[] { MarketSector.Finance }),
            M("MORN_029",
                "Tariff Hike Protects Domestic Automakers but Raises Retail Prices",
                "New import duties improved pricing power for US vehicle assembly plants while adding cost pressure to imported consumer goods and electronics.",
                new[] { MarketSector.Automotive }, new[] { MarketSector.ConsumerGoods, MarketSector.Technology }),
            M("MORN_030",
                "Drug Pricing Reform Lowers Consumer Bills but Trims Healthcare Profits",
                "Expanded federal price caps are expected to free up household discretionary spending while squeezing revenue growth at specialty healthcare firms.",
                new[] { MarketSector.ConsumerGoods }, new[] { MarketSector.Healthcare }),
            M("MORN_031",
                "Grid Expansion Package Boosts Power Utilities and Industrial Metals",
                "Utility transmission upgrades are generating multi-year backlogs for energy infrastructure firms even as higher borrowing rates weigh on property developers.",
                new[] { MarketSector.Energy }, new[] { MarketSector.RealEstate }),
            M("MORN_032",
                "Cybersecurity Mandate Lifts Tech and Defense Contractors Over Telecoms",
                "New federal zero-trust compliance deadlines lifted demand for cloud security and tactical defense software while increasing carrier upgrade costs.",
                new[] { MarketSector.Technology, MarketSector.Defence }, new[] { MarketSector.Telecommunications }),
            M("MORN_033",
                "Stricter Fuel Standards Accelerate EV Orders While Dragging Refiners",
                "Updated mileage targets prompted fleet buyers to pull forward electric vehicle orders while dampening long-term gasoline refining projections.",
                new[] { MarketSector.Automotive }, new[] { MarketSector.Energy }),
            M("MORN_034",
                "Industrial Automation Wave Supports Tech and Chemicals Over Legacy Auto",
                "Factory robotics and smart-material upgrades lifted supplier orders, though retooling downtime trimmed near-term vehicle assembly guidance.",
                new[] { MarketSector.Technology, MarketSector.Chemicals }, new[] { MarketSector.Automotive }),
            M("MORN_035",
                "Strong Dollar Aids US Shoppers but Hurts Defense and Chemical Exports",
                "A firmer currency lowered imported retail input costs for consumer brands while making overseas aerospace and specialty chemical bids less competitive.",
                new[] { MarketSector.ConsumerGoods }, new[] { MarketSector.Defence, MarketSector.Chemicals }),
            M("MORN_036",
                "Healthcare Campus Construction Lifts Real Estate and Medical Firms",
                "Hospital networks announced major outpatient facility builds across growing metro suburbs, boosting medical REIT leasing and healthcare capacity.",
                new[] { MarketSector.RealEstate, MarketSector.Healthcare }, null),
            M("MORN_037",
                "Spectrum Auction Prices Surge, Benefiting Treasury-Backed Lenders",
                "Higher-than-expected wireless bidding pushed up financing fees for corporate banks while stretching capital budgets for telecom operators.",
                new[] { MarketSector.Finance }, new[] { MarketSector.Telecommunications }),
            M("MORN_038",
                "Reshoring Drive Lifts Domestic Chemicals and Real Estate Logistics",
                "Manufacturers expanding US warehousing and raw-material production signed long-term industrial leases and domestic chemical supply agreements.",
                new[] { MarketSector.Chemicals, MarketSector.RealEstate }, null),
            M("MORN_039",
                "Commodity Freight Bottlenecks Strain Consumer Goods and Auto Plants",
                "Port congestion and rail scheduling delays pushed up delivery times for household staples and stamped automotive components nationwide.",
                null, new[] { MarketSector.ConsumerGoods, MarketSector.Automotive }),
            M("MORN_040",
                "Tighter Credit Scoring Slows Consumer Spending and Regional Banking",
                "Stricter underwriting guidelines lowered revolving card issuance and trimmed big-ticket household discretionary purchases across major metro areas.",
                null, new[] { MarketSector.Finance, MarketSector.ConsumerGoods }),
            M("MORN_041",
                "Domestic Refining Expansion Raises Energy Output and Chemical Supply",
                "New Gulf Coast processing units entered commercial service, increasing regional fuel availability and petrochemical feedstock volumes.",
                new[] { MarketSector.Energy, MarketSector.Chemicals }, null),
            M("MORN_042",
                "Next-Gen Tower Upgrades Drive Telecom Revenue and Defense Comms",
                "Completed mid-band spectrum deployments boosted carrier network capacity while supporting encrypted tactical communications contracts.",
                new[] { MarketSector.Telecommunications, MarketSector.Defence }, null)
        };

        var breaking = new List<NewsEntry>
        {
            // Every sector positive & negative represented in Breaking News
            B("BRK_001",
                "BREAKING: Major US Cloud Provider Reports Record Enterprise Backlog",
                "An unexpected mid-day filing revealed multi-year server and AI hosting commitments well ahead of Wall Street estimates, sparking a rally across technology stocks.",
                new[] { MarketSector.Technology }, null),
            B("BRK_002",
                "BREAKING: Critical Firmware Flaw Triggers Nationwide Enterprise Patch",
                "Cybersecurity researchers disclosed a severe vulnerability affecting widely deployed data center hardware, raising liability concerns across the technology sector.",
                null, new[] { MarketSector.Technology }),
            B("BRK_003",
                "BREAKING: FDA Grants Surprise Full Approval to Breakthrough Therapy",
                "Federal health regulators approved a widely watched cardiac and metabolic treatment months ahead of schedule, energizing healthcare investors.",
                new[] { MarketSector.Healthcare }, null),
            B("BRK_004",
                "BREAKING: Safety Review Halts Late-Stage Clinical Trial Enrollment",
                "An independent monitoring board recommended pausing patient dosing pending additional data review, weighing sharply on healthcare shares.",
                null, new[] { MarketSector.Healthcare }),
            B("BRK_005",
                "BREAKING: Major US Banks Pass Federal Stress Test With Excess Capital",
                "Mid-day central bank results cleared top lenders to expand commercial lending and reinforce balance sheets with strong liquidity cushions.",
                new[] { MarketSector.Finance }, null),
            B("BRK_006",
                "BREAKING: Regional Credit Union Warns of Rising Commercial Defaults",
                "An unscheduled reserve charge linked to distressed office borrowers rattled banking sentiment and pushed financial stocks lower.",
                null, new[] { MarketSector.Finance }),
            B("BRK_007",
                "BREAKING: Pipeline Outage Tightens US Mid-Continent Fuel Supplies",
                "An unplanned compressor shutdown reduced crude throughput along a major transit corridor, lifting domestic energy pricing expectations.",
                new[] { MarketSector.Energy }, null),
            B("BRK_008",
                "BREAKING: OPEC+ Signals Unexpected Production Output Increase",
                "Delegates announced plans to restore additional barrels sooner than forecast, sending benchmark oil prices and energy stocks sharply lower.",
                null, new[] { MarketSector.Energy }),
            B("BRK_009",
                "BREAKING: Breakthrough Solid-State Battery Cuts EV Charge Time in Half",
                "Independent lab validation confirmed higher energy density and lower cell costs, igniting strong buying across US automotive manufacturers.",
                new[] { MarketSector.Automotive }, null),
            B("BRK_010",
                "BREAKING: Federal Regulators Order Immediate Brake Module Recall",
                "Safety inspectors mandated inspections across hundreds of thousands of late-model trucks and SUVs, raising warranty expense concerns for automakers.",
                null, new[] { MarketSector.Automotive }),
            B("BRK_011",
                "BREAKING: Emergency Defense Supplemental Clears Congress",
                "Bipartisan leadership finalized accelerated funding for munitions replenishment, radar upgrades, and naval readiness contracts.",
                new[] { MarketSector.Defence }, null),
            B("BRK_012",
                "BREAKING: Major Aerospace Test Flight Scrubbed Over Propulsion Fault",
                "An aborted mid-morning engine test pushed back delivery schedules on a flagship defense program, pressuring sector valuations.",
                null, new[] { MarketSector.Defence }),
            B("BRK_013",
                "BREAKING: Surprise Consumer Confidence Jump Fuels Retail Rally",
                "Mid-day survey data recorded the strongest household spending sentiment in fourteen months, lifting packaged food and retail stocks.",
                new[] { MarketSector.ConsumerGoods }, null),
            B("BRK_014",
                "BREAKING: Nationwide Cold-Chain Recall Hits Packaged Food Brands",
                "Distributors pulled multiple staple product lines after a third-party inspection issue, pressuring margins across consumer goods companies.",
                null, new[] { MarketSector.ConsumerGoods }),
            B("BRK_015",
                "BREAKING: Global Grain Shortage Drives Urgent Fertilizer Restocking",
                "International export curbs sparked sudden forward orders for domestic crop nutrients and specialty agricultural chemicals.",
                new[] { MarketSector.Chemicals }, null),
            B("BRK_016",
                "BREAKING: Fire Halts Production at Gulf Coast Polymer Complex",
                "Emergency crews contained a blaze at a key resin facility, disrupting specialty material deliveries and raising outage costs for chemical firms.",
                null, new[] { MarketSector.Chemicals }),
            B("BRK_017",
                "BREAKING: Treasury Yields Plunge After Cooling Inflation Print",
                "Sudden bond-market repricing lowered commercial refinancing expectations and boosted real estate investment trusts across the board.",
                new[] { MarketSector.RealEstate }, null),
            B("BRK_018",
                "BREAKING: Anchor Tenant Exits Flagship Urban Office Portfolio",
                "A surprise lease termination notice left millions of square feet returning to the market, pressuring commercial real estate valuations.",
                null, new[] { MarketSector.RealEstate }),
            B("BRK_019",
                "BREAKING: FCC Approves Accelerated Mid-Band Spectrum Deployment",
                "Cleared interference rules allow national carriers to activate high-capacity wireless channels immediately, cutting projected network build costs.",
                new[] { MarketSector.Telecommunications }, null),
            B("BRK_020",
                "BREAKING: Severe Fiber Cut Disrupts Regional Wireless Service",
                "Multiple metropolitan zones reported prolonged voice and data outages after construction damage severed a primary telecom backbone trunk.",
                null, new[] { MarketSector.Telecommunications }),

            // Multi-sector opposing Breaking News
            B("BRK_021",
                "BREAKING: Surprise Rate Hike Jolts Banks Higher, Hits Real Estate",
                "An unexpected hawkish policy statement widened bank net interest margins while triggering immediate repricing across rate-sensitive property stocks.",
                new[] { MarketSector.Finance }, new[] { MarketSector.RealEstate }),
            B("BRK_022",
                "BREAKING: Diesel Spike Boosts Energy While Squeezing Consumer & Auto",
                "A sudden surge in distillate prices bolstered energy producer margins but raised immediate freight and fuel headwinds for retail and automotive firms.",
                new[] { MarketSector.Energy }, new[] { MarketSector.ConsumerGoods, MarketSector.Automotive }),
            B("BRK_023",
                "BREAKING: Export Ban Lifts US Chemicals, Weighs on Tech Hardware",
                "Emergency trade restrictions boosted domestic raw-material suppliers while disrupting specialty electronics component imports.",
                new[] { MarketSector.Chemicals }, new[] { MarketSector.Technology }),
            B("BRK_024",
                "BREAKING: Satellite Contract Win Boosts Defense Over Commercial Telecom",
                "Regulators shifted reserved spectrum rights toward national security communications, lifting defense contractors while trimming carrier expansion plans.",
                new[] { MarketSector.Defence }, new[] { MarketSector.Telecommunications }),
            B("BRK_025",
                "BREAKING: Emergency Health Mandate Aids Healthcare, Slows Retail Traffic",
                "Temporary public health guidance spurred clinic visits and diagnostic demand while curbing foot traffic at malls and big-box consumer outlets.",
                new[] { MarketSector.Healthcare }, new[] { MarketSector.ConsumerGoods }),
            B("BRK_026",
                "BREAKING: Oil Price Collapse Lifts Auto & Consumer, Hits Energy Hard",
                "A steep selloff in crude futures boosted household purchasing power and auto demand expectations while slashing near-term energy revenue forecasts.",
                new[] { MarketSector.Automotive, MarketSector.ConsumerGoods }, new[] { MarketSector.Energy })
        };

        db.SetEntries(morning, breaking);

        if (isNew)
        {
            AssetDatabase.CreateAsset(db, NewsAssetPath);
        }
        else
        {
            EditorUtility.SetDirty(db);
        }

        LogCoverage("Morning", morning);
        LogCoverage("Breaking", breaking);
        Debug.Log($"[BuildMarketDataAssets] Saved {NewsAssetPath} (Morning={morning.Count}, Breaking={breaking.Count})");
    }

    private static NewsEntry M(string id, string headline, string body, MarketSector[] pos, MarketSector[] neg)
    {
        return new NewsEntry(
            id,
            headline,
            body,
            NewsType.Morning,
            pos != null ? new List<MarketSector>(pos) : new List<MarketSector>(),
            neg != null ? new List<MarketSector>(neg) : new List<MarketSector>());
    }

    private static NewsEntry B(string id, string headline, string body, MarketSector[] pos, MarketSector[] neg)
    {
        return new NewsEntry(
            id,
            headline,
            body,
            NewsType.Breaking,
            pos != null ? new List<MarketSector>(pos) : new List<MarketSector>(),
            neg != null ? new List<MarketSector>(neg) : new List<MarketSector>());
    }

    private static void LogCoverage(string label, List<NewsEntry> entries)
    {
        var posCounts = new Dictionary<MarketSector, int>();
        var negCounts = new Dictionary<MarketSector, int>();
        int multi = 0;

        foreach (MarketSector s in Enum.GetValues(typeof(MarketSector)))
        {
            posCounts[s] = 0;
            negCounts[s] = 0;
        }

        foreach (var e in entries)
        {
            if (e.PositiveSectors.Count > 0 && e.NegativeSectors.Count > 0) multi++;
            foreach (var s in e.PositiveSectors) posCounts[s]++;
            foreach (var s in e.NegativeSectors) negCounts[s]++;
        }

        Debug.Log($"[BuildMarketDataAssets] {label}: total={entries.Count}, multiSectorOpposing={multi}");
        foreach (MarketSector s in Enum.GetValues(typeof(MarketSector)))
        {
            Debug.Log($"  {s}: +{posCounts[s]} / -{negCounts[s]}");
        }
    }
}
