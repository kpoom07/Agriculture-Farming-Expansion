#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using AgricultureExpansion.Models;

namespace AgricultureExpansion.Competition
{
    /// <summary>
    /// Section 23: Dynamic AI Farming Competitors & Shared Market Competition.
    /// Operates strictly under real economic rules: limited starting capital, premises rent,
    /// employee wages, real resource/utility costs, supply/demand price elasticity, sales-based
    /// market share, expansion, downsizing, product transition, and closure after sustained losses.
    /// Clearly marked as background-simulated (IsVisiblySimulated = false) because Big Ambitions'
    /// ModAPI does not expose AI physical 3D furniture placement inside leased warehouses.
    /// </summary>
    public sealed class CompetitorAIService
    {
        private sealed class CompetitorArchetype
        {
            public string Id { get; }
            public string Name { get; }
            public CompetitorProfileType Profile { get; }
            public FarmBusinessKind BusinessType { get; }
            public string DefaultProductId { get; }
            public float StartingCapital { get; }
            public float DailyRent { get; }
            public int InitialUnits { get; }
            public int InitialEmployees { get; }
            public ProduceQuality InitialQuality { get; }
            public float PriceStrategyMultiplier { get; }

            public CompetitorArchetype(
                string id, string name, CompetitorProfileType profile, FarmBusinessKind kind,
                string productId, float capital, float rent, int units, int staff, ProduceQuality quality, float priceMult)
            {
                Id = id;
                Name = name;
                Profile = profile;
                BusinessType = kind;
                DefaultProductId = productId;
                StartingCapital = capital;
                DailyRent = rent;
                InitialUnits = units;
                InitialEmployees = staff;
                InitialQuality = quality;
                PriceStrategyMultiplier = priceMult;
            }
        }

        private static readonly CompetitorArchetype[] Archetypes =
        {
            new("comp_budget_greens", "ValueHarvest Agro", CompetitorProfileType.BudgetProducer, FarmBusinessKind.GreenhouseFarm,
                "ba:itemname_lettuce", 45000f, 380f, 6, 3, ProduceQuality.Normal, 0.88f),
            new("comp_premium_berry", "Aurelia Organic Gardens", CompetitorProfileType.PremiumGrower, FarmBusinessKind.HydroponicFarm,
                "agrifarm:itemname_strawberry", 85000f, 520f, 5, 4, ProduceQuality.Premium, 1.24f),
            new("comp_hydro_tech", "AeroLeaf Hydroponics", CompetitorProfileType.HydroponicsSpecialist, FarmBusinessKind.HydroponicFarm,
                "ba:itemname_tomato", 70000f, 480f, 6, 4, ProduceQuality.Good, 1.04f),
            new("comp_livestock_pro", "MeadowCrest Dairy & Poultry", CompetitorProfileType.LivestockSpecialist, FarmBusinessKind.DairyFarm,
                "ba:itemname_milk", 95000f, 560f, 5, 4, ProduceQuality.Good, 1.00f),
            new("comp_integrated_corp", "OmniAgri Foods Group", CompetitorProfileType.IntegratedAgribusiness, FarmBusinessKind.ProcessingFacility,
                "agrifarm:itemname_bottledmilk", 140000f, 720f, 8, 6, ProduceQuality.Good, 0.98f),
            new("comp_family_farm", "Miller Family Orchard", CompetitorProfileType.LocalFamilyFarm, FarmBusinessKind.Orchard,
                "ba:itemname_apple", 32000f, 260f, 4, 2, ProduceQuality.Normal, 0.95f)
        };

        private static readonly (string ProductId, string Name, float BasePrice, int BaseDemand, float UnitInputCost)[] TrackedProducts =
        {
            ("ba:itemname_lettuce", "Bag of Lettuce", 11.0f, 180, 3.2f),
            ("ba:itemname_tomato", "Bag of Tomatoes", 15.0f, 160, 4.4f),
            ("agrifarm:itemname_strawberry", "Fresh Strawberries", 22.0f, 110, 6.8f),
            ("ba:itemname_apple", "Bag of Apples", 13.5f, 150, 3.8f),
            ("agrifarm:itemname_eggs", "Fresh Farm Eggs", 13.0f, 170, 3.9f),
            ("ba:itemname_milk", "Milk", 14.0f, 160, 4.5f),
            ("agrifarm:itemname_bottledmilk", "Pasteurized Bottled Milk", 19.0f, 140, 6.5f),
            ("agrifarm:itemname_fruitjuice", "Cold-Pressed Fruit Juice", 21.0f, 120, 7.2f)
        };

        private readonly FarmConfigDatabase _config;

        public CompetitorAIService(FarmConfigDatabase config)
        {
            _config = config;
        }

        public void EnsureInitialized(FarmSaveData save, int currentDay)
        {
            save.Competitors ??= new List<CompetitorCompanyData>();
            save.MarketSnapshots ??= new List<ProductMarketSnapshot>();
            save.MarketNews ??= new List<MarketNewsEvent>();

            foreach (var p in TrackedProducts)
            {
                if (!save.MarketSnapshots.Any(m => string.Equals(m.ProductId, p.ProductId, StringComparison.OrdinalIgnoreCase)))
                {
                    save.MarketSnapshots.Add(new ProductMarketSnapshot
                    {
                        ProductId = p.ProductId,
                        DisplayName = p.Name,
                        BaseMarketPrice = p.BasePrice,
                        CurrentMarketPrice = p.BasePrice,
                        DailyMarketDemand = p.BaseDemand
                    });
                }
            }

            if (!_config.CompetitorSettings.EnableCompetitors)
                return;

            int maxComps = Math.Max(0, Math.Min(_config.CompetitorSettings.MaxCompetitorCompanies, Archetypes.Length));
            if (save.Competitors.Count == 0 && maxComps > 0)
            {
                for (int i = 0; i < maxComps; i++)
                {
                    var arch = Archetypes[i];
                    var prod = TrackedProducts.First(p => p.ProductId == arch.DefaultProductId);
                    var comp = new CompetitorCompanyData
                    {
                        CompanyId = arch.Id,
                        CompanyName = arch.Name,
                        Profile = arch.Profile,
                        BusinessType = arch.BusinessType,
                        PrimaryProductId = prod.ProductId,
                        PrimaryProductName = prod.Name,
                        IsVisiblySimulated = false,
                        StartingCapital = arch.StartingCapital,
                        CashBalance = arch.StartingCapital,
                        DailyPremisesRent = arch.DailyRent,
                        EquipmentUnits = arch.InitialUnits,
                        DailyProductionCapacity = arch.InitialUnits * 14,
                        EmployeeCount = arch.InitialEmployees,
                        DailyWageCost = arch.InitialEmployees * 185f,
                        UnitProductionCost = prod.UnitInputCost,
                        ProductQuality = arch.InitialQuality,
                        SellingPrice = (float)Math.Round(prod.BasePrice * arch.PriceStrategyMultiplier, 2),
                        LifecycleStatus = CompetitorLifecycleStatus.Operating,
                        FinancialStatus = CompetitorFinancialStatus.Healthy,
                        FoundedDay = currentDay
                    };
                    save.Competitors.Add(comp);
                    AddNews(save, currentDay, comp.CompanyName, $"{comp.CompanyName} ({comp.Profile}) entered the {comp.PrimaryProductName} market.");
                }
            }
        }

        public int ProcessDailyMarketAndCompetitors(
            FarmSaveData save,
            int currentDay,
            bool enableCompetitors,
            float aggressivenessMultiplier,
            Dictionary<string, int>? playerDailyOutputByProduct = null)
        {
            EnsureInitialized(save, currentDay);

            if (!enableCompetitors || !_config.CompetitorSettings.EnableCompetitors)
                return 0;

            int newsCreated = 0;
            var cfg = _config.CompetitorSettings;
            float priceSens = Math.Max(0.1f, cfg.MarketPriceSensitivity);
            float agg = Math.Max(0.1f, cfg.CompetitorAggressiveness * aggressivenessMultiplier);

            // Step 1: Each active competitor pays operating costs & produces goods using real cash/input accounting
            foreach (var comp in save.Competitors)
            {
                if (comp.LifecycleStatus == CompetitorLifecycleStatus.Closed)
                    continue;

                comp.DailyUnitsProduced = 0;
                comp.DailyUnitsSold = 0;
                comp.DailyRevenue = 0f;

                float fixedCosts = comp.DailyPremisesRent + comp.DailyWageCost + (comp.EquipmentUnits * 22f);
                comp.DailyUtilityCost = comp.EquipmentUnits * 22f;

                // Determine how many units competitor can afford to produce (zero free resources!)
                int maxAffordable = comp.UnitProductionCost > 0.01f
                    ? (int)Math.Floor(Math.Max(0f, comp.CashBalance - fixedCosts) / comp.UnitProductionCost)
                    : 0;
                int targetUnits = Math.Min(comp.DailyProductionCapacity, Math.Max(0, maxAffordable));

                float resourceCost = targetUnits * comp.UnitProductionCost;
                comp.DailyResourceCost = resourceCost;
                comp.CashBalance -= (fixedCosts + resourceCost);
                comp.DailyUnitsProduced = targetUnits;
                comp.UnsoldInventory += targetUnits;
            }

            // Step 2: Shared Market Clearing (Player + Competitors compete on price, quality, and supply vs demand)
            foreach (var snap in save.MarketSnapshots)
            {
                int playerSupply = 0;
                if (playerDailyOutputByProduct != null && playerDailyOutputByProduct.TryGetValue(snap.ProductId, out var pOut))
                    playerSupply = pOut;

                var activeProducers = save.Competitors
                    .Where(c => c.LifecycleStatus != CompetitorLifecycleStatus.Closed &&
                                string.Equals(c.PrimaryProductId, snap.ProductId, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                int compSupply = activeProducers.Sum(c => c.UnsoldInventory);
                int totalSupply = playerSupply + compSupply;

                snap.PlayerDailySupply = playerSupply;
                snap.CompetitorDailySupply = compSupply;

                // Supply/Demand price elasticity (excess supply lowers price, shortage raises price)
                float supplyDemandRatio = snap.DailyMarketDemand > 0 ? (float)totalSupply / snap.DailyMarketDemand : 1f;
                float priceAdjustment = 1f - ((supplyDemandRatio - 1f) * 0.35f * priceSens);
                priceAdjustment = Math.Max(0.65f, Math.Min(1.45f, priceAdjustment));
                snap.CurrentMarketPrice = (float)Math.Round(snap.BaseMarketPrice * priceAdjustment, 2);

                int remainingDemand = snap.DailyMarketDemand;

                // Allocate sales proportionally weighted by competitiveness (quality / price)
                float playerWeight = playerSupply > 0 ? playerSupply * 1.05f : 0f;
                var compWeights = new Dictionary<string, float>();
                float totalWeight = playerWeight;

                foreach (var c in activeProducers)
                {
                    float qMult = c.ProductQuality switch
                    {
                        ProduceQuality.Poor => 0.72f,
                        ProduceQuality.Normal => 1.00f,
                        ProduceQuality.Good => 1.15f,
                        ProduceQuality.Premium => 1.32f,
                        _ => 1.0f
                    };
                    float priceAdvantage = c.SellingPrice > 0.1f ? Math.Max(0.6f, Math.Min(1.4f, snap.CurrentMarketPrice / c.SellingPrice)) : 1f;
                    float w = c.UnsoldInventory * qMult * priceAdvantage;
                    compWeights[c.CompanyId] = w;
                    totalWeight += w;
                }

                int playerSales = 0;
                int totalCompSales = 0;

                if (totalWeight > 0.01f && remainingDemand > 0)
                {
                    if (playerSupply > 0)
                    {
                        playerSales = Math.Min(playerSupply, (int)Math.Round(remainingDemand * (playerWeight / totalWeight)));
                    }

                    foreach (var c in activeProducers)
                    {
                        int sold = Math.Min(c.UnsoldInventory, (int)Math.Round(remainingDemand * (compWeights[c.CompanyId] / totalWeight)));
                        c.DailyUnitsSold = sold;
                        c.UnsoldInventory -= sold;
                        // Perishable spoilage of unsold stock (15% daily)
                        if (c.UnsoldInventory > 0)
                            c.UnsoldInventory = (int)Math.Floor(c.UnsoldInventory * 0.85f);

                        float effectivePrice = (c.SellingPrice * 0.6f) + (snap.CurrentMarketPrice * 0.4f);
                        c.DailyRevenue = sold * effectivePrice;
                        c.CashBalance += c.DailyRevenue;
                        c.TotalCumulativeSales += sold;
                        totalCompSales += sold;
                    }
                }

                snap.PlayerDailySales = playerSales;
                snap.CompetitorDailySales = totalCompSales;
                snap.UnsoldMarketInventory = activeProducers.Sum(c => c.UnsoldInventory);

                int totalMarketSales = playerSales + totalCompSales;
                if (totalMarketSales > 0)
                {
                    snap.PlayerMarketSharePct = (float)Math.Round((playerSales * 100f) / totalMarketSales, 1);
                    snap.CompetitorMarketSharePct = (float)Math.Round((totalCompSales * 100f) / totalMarketSales, 1);
                    foreach (var c in activeProducers)
                        c.MarketSharePct = (float)Math.Round((c.DailyUnitsSold * 100f) / totalMarketSales, 1);
                }
                else
                {
                    snap.PlayerMarketSharePct = 0f;
                    snap.CompetitorMarketSharePct = 0f;
                    foreach (var c in activeProducers)
                        c.MarketSharePct = 0f;
                }
            }

            // Step 3: Competitor strategic decisions (pricing, expansion, downsizing, transition, bankruptcy)
            foreach (var comp in save.Competitors)
            {
                if (comp.LifecycleStatus == CompetitorLifecycleStatus.Closed)
                    continue;

                float totalDailyCost = comp.DailyPremisesRent + comp.DailyWageCost + comp.DailyResourceCost + comp.DailyUtilityCost;
                comp.DailyNetProfit = comp.DailyRevenue - totalDailyCost;

                if (comp.DailyNetProfit >= 0f)
                {
                    comp.ConsecutiveProfitDays++;
                    comp.ConsecutiveLossDays = 0;
                }
                else
                {
                    comp.ConsecutiveLossDays++;
                    comp.ConsecutiveProfitDays = 0;
                }

                comp.FinancialStatus = comp.CashBalance < comp.StartingCapital * 0.30f || comp.ConsecutiveLossDays >= 4
                    ? CompetitorFinancialStatus.Struggling
                    : (comp.CashBalance >= comp.StartingCapital * 1.15f ? CompetitorFinancialStatus.Healthy : CompetitorFinancialStatus.Stable);

                var market = save.MarketSnapshots.FirstOrDefault(m =>
                    string.Equals(m.ProductId, comp.PrimaryProductId, StringComparison.OrdinalIgnoreCase));

                // Dynamic pricing reaction
                if (market != null)
                {
                    float targetPrice = comp.Profile == CompetitorProfileType.BudgetProducer
                        ? market.CurrentMarketPrice * (0.90f - 0.04f * agg)
                        : (comp.Profile == CompetitorProfileType.PremiumGrower
                            ? market.CurrentMarketPrice * 1.20f
                            : market.CurrentMarketPrice * 1.00f);
                    comp.SellingPrice = (float)Math.Round(Math.Max(comp.UnitProductionCost * 1.15f, (comp.SellingPrice * 0.7f) + (targetPrice * 0.3f)), 2);
                }

                // Bankruptcy / Closure only after sustained losses (never on a single bad cycle!)
                if (cfg.CompetitorBankruptcyEnabled &&
                    (comp.CashBalance <= 0f || comp.ConsecutiveLossDays >= cfg.ConsecutiveLossDaysForClosure))
                {
                    comp.LifecycleStatus = CompetitorLifecycleStatus.Closed;
                    comp.ClosedDay = currentDay;
                    comp.DailyProductionCapacity = 0;
                    comp.EmployeeCount = 0;
                    comp.DailyWageCost = 0f;
                    AddNews(save, currentDay, comp.CompanyName, $"{comp.CompanyName} closed down after sustained financial losses.");
                    newsCreated++;
                }
                // Expansion when consistently profitable and holding sufficient capital
                else if (comp.ConsecutiveProfitDays >= 5 && comp.CashBalance > comp.StartingCapital * 1.35f && comp.EquipmentUnits < 20)
                {
                    float expansionCost = 6500f;
                    comp.CashBalance -= expansionCost;
                    comp.EquipmentUnits += 2;
                    comp.DailyProductionCapacity = comp.EquipmentUnits * 14;
                    comp.EmployeeCount += 1;
                    comp.DailyWageCost = comp.EmployeeCount * 185f;
                    comp.ConsecutiveProfitDays = 0;
                    comp.LifecycleStatus = CompetitorLifecycleStatus.Expanding;
                    AddNews(save, currentDay, comp.CompanyName, $"{comp.CompanyName} expanded {comp.PrimaryProductName} capacity to {comp.DailyProductionCapacity}/day.");
                    newsCreated++;
                }
                // Downsizing when losing money for several days
                else if (comp.ConsecutiveLossDays >= 4 && comp.EquipmentUnits > 2)
                {
                    comp.EquipmentUnits -= 1;
                    comp.DailyProductionCapacity = comp.EquipmentUnits * 14;
                    if (comp.EmployeeCount > 1) comp.EmployeeCount -= 1;
                    comp.DailyWageCost = comp.EmployeeCount * 185f;
                    comp.LifecycleStatus = CompetitorLifecycleStatus.Downsizing;
                    AddNews(save, currentDay, comp.CompanyName, $"{comp.CompanyName} downsized operations due to tight margins.");
                    newsCreated++;
                }
                else
                {
                    comp.LifecycleStatus = comp.EquipmentUnits >= 10
                        ? CompetitorLifecycleStatus.Maturity
                        : CompetitorLifecycleStatus.Operating;
                }
            }

            return newsCreated;
        }

        public float GetMarketPriceMultiplier(FarmSaveData save, string productId)
        {
            var snap = save.MarketSnapshots?.FirstOrDefault(m =>
                string.Equals(m.ProductId, productId, StringComparison.OrdinalIgnoreCase));
            if (snap == null || snap.BaseMarketPrice <= 0.01f)
                return 1.0f;

            return Math.Max(0.65f, Math.Min(1.45f, snap.CurrentMarketPrice / snap.BaseMarketPrice));
        }

        private static void AddNews(FarmSaveData save, int day, string companyName, string headline)
        {
            save.MarketNews.Insert(0, new MarketNewsEvent
            {
                EventId = $"news_{day}_{save.MarketNews.Count}_{Math.Abs(headline.GetHashCode())}",
                Day = day,
                CompanyName = companyName,
                Headline = headline
            });
            if (save.MarketNews.Count > 30)
                save.MarketNews.RemoveRange(30, save.MarketNews.Count - 30);
        }
    }
}
