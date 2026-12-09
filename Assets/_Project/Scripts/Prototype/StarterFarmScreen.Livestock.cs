using System;
using System.Collections.Generic;
using FarmLand.Empire.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout livestockPanel;
        private Label livestockSummary;
        private Button sellMilk;
        private Button sellEggs;
        private Button sellWool;
        private Button sellMeat;
        private Button buildMeatProcessor;
        private Button cancelProcessing;
        private Guid? pendingProcessing;
        private FarmAnimal[] pedigreeAnimals;
        private Button buildHatchery;
        private Button mixPoultryFeed;
        private double nextPoultryRefresh;
        private readonly Dictionary<Guid, HashSet<Guid>> animalAncestry = new Dictionary<Guid, HashSet<Guid>>();
        private ScrollView animalList;
        private FarmAnimal[] displayedAnimals;
        private Foldout pedigreePanel;
        private DropdownField pedigreeAnimal;
        private VisualElement pedigreeTree;
        private readonly Dictionary<string, Button> animalPurchases = new Dictionary<string, Button>();
        private readonly List<(FarmAnimal Animal, Label Status, Button Action, Button Water, Button Treat, Button Process)> animalRows =
            new List<(FarmAnimal, Label, Button, Button, Button, Button)>();

        private void BuildLivestockPanel()
        {
            livestockPanel = new Foldout { text = "Livestock", value = false };
            BindLabel(value => livestockPanel.text = value, "Livestock", "Ganado");
            controls.Add(livestockPanel);
            livestockSummary = new Label();
            livestockPanel.Add(livestockSummary);
            sellMilk = new Button(() => SellAnimalProduct("milk"));
            sellEggs = new Button(() => SellAnimalProduct("eggs"));
            livestockPanel.Add(sellMilk);
            livestockPanel.Add(sellEggs);
            sellWool = new Button(() => SellAnimalProduct("wool"));
            livestockPanel.Add(sellWool);
            sellMeat = new Button(() => SellAnimalProduct("meat"));
            buildMeatProcessor = new Button(BuildMeatProcessor);
            cancelProcessing = new Button(() => pendingProcessing = null) { text = Translate("Cancel processing", "Cancelar procesamiento") };
            livestockPanel.Add(sellMeat);
            livestockPanel.Add(buildMeatProcessor);
            livestockPanel.Add(cancelProcessing);
            pendingProcessing = null;
            buildHatchery = new Button(() => RunHatcheryCommand(false));
            mixPoultryFeed = new Button(() => RunHatcheryCommand(true));
            livestockPanel.Add(buildHatchery);
            livestockPanel.Add(mixPoultryFeed);
            animalPurchases.Clear();
            foreach (string species in new[] { "goat", "chicken", "cow", "sheep", "duck", "buffalo" })
            {
                var button = new Button(() => BuyAnimal(species));
                animalPurchases.Add(species, button);
                livestockPanel.Add(button);
            }

            animalList = new ScrollView();
            animalList.style.maxHeight = 180;
            livestockPanel.Add(animalList);
            BuildBreedingPanel();
            pedigreePanel = new Foldout { text = "Family tree", value = false };
            BindLabel(value => pedigreePanel.text = value, "Family tree", "Árbol genealógico");
            livestockPanel.Add(pedigreePanel);
            pedigreeAnimal = new DropdownField("Animal");
            pedigreeAnimal.RegisterValueChangedCallback(_ => RenderPedigree());
            pedigreePanel.Add(pedigreeAnimal);
            pedigreeTree = new VisualElement();
            pedigreePanel.Add(pedigreeTree);
            displayedAnimals = null;
            animalRows.Clear();
        }

        private void RenderLivestock()
        {
            FarmLivestock livestock = farm?.Livestock;
            bool available = livestock != null && farm.Wallet != null;
            livestockPanel.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
            if (!available) return;

            bool canAct = !busy && !reloadRequired && pending == null;
            bool canProduce = farm.Inventory.Milk.HasValue && farm.Inventory.Eggs.HasValue;
            livestockSummary.text = canProduce
                ? $"{livestock.Animals.Length}/{livestock.Capacity} animals · Milk: {farm.Inventory.Milk} · Eggs: {farm.Inventory.Eggs}"
                : $"{livestock.Animals.Length}/{livestock.Capacity} animals";
            RenderAnimalSale(sellMilk, "milk", canAct);
            RenderAnimalSale(sellEggs, "eggs", canAct);
            RenderAnimalSale(sellWool, "wool", canAct);
            if (AnimalStock("meat") > 0) livestockSummary.text += $" · Meat: {AnimalStock("meat")}";
            RenderAnimalSale(sellMeat, "meat", canAct && livestock.Processor?.Owned == true);
            FarmMeatProcessor processor = livestock.Processor;
            buildMeatProcessor.style.display = processor != null && !processor.Owned && farm.Expansion?.Owned == true
                ? DisplayStyle.Flex : DisplayStyle.None;
            if (processor != null)
            {
                buildMeatProcessor.text = Translate($"Build meat processor · {processor.Price} coins", $"Construir planta de carne · {processor.Price} monedas");
                buildMeatProcessor.SetEnabled(canAct && farm.Wallet.Coins >= processor.Price);
            }
            cancelProcessing.style.display = pendingProcessing.HasValue ? DisplayStyle.Flex : DisplayStyle.None;
            if (AnimalSalePrice("wool") > 0) livestockSummary.text += $" · Wool: {AnimalStock("wool")}";
            RenderHatchery(livestock.Hatchery, canAct);
            foreach (var entry in animalPurchases)
            {
                int price = livestock.Prices.TryGetValue(entry.Key, out int cost) ? cost : 0;
                bool unlocked = CanHouseAnimal(entry.Key);
                entry.Value.style.display = price > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                entry.Value.text = Translate($"Buy {SpeciesLabel(entry.Key)} · {price} coins", $"Comprar {SpeciesLabel(entry.Key)} · {price} monedas");
                int free = AvailableHousing(livestock, entry.Key);
                if (!unlocked) entry.Value.text += Translate(" · requires expansion", " · requiere ampliación");
                else if (livestock.Housing != null && livestock.Housing.TryGetValue(entry.Key, out AnimalHousing shelter))
                    entry.Value.text += $" · {shelter.Name} ({free} free)";
                entry.Value.SetEnabled(canAct && HasProgressionUnlock("livestock") && unlocked && free > 0 && price > 0 && farm.Wallet.Coins >= price &&
                    livestock.Animals.Length + (livestock.Breeding == null ? 0 : 1) < livestock.Capacity);
            }

            if (!ReferenceEquals(displayedAnimals, livestock.Animals)) RebuildAnimalRows(livestock.Animals);
            double elapsed = FarmElapsedSeconds;
            RenderBreeding(livestock, elapsed, canAct);
            foreach (var row in animalRows)
            {
                bool fed = row.Animal.ProductReadyAt.HasValue;
                double remaining = fed ? (row.Animal.ProductReadyAt.Value - farm.ServerTime).TotalSeconds - elapsed : 0;
                double maturity = AnimalMaturityRemaining(row.Animal, elapsed);
                row.Status.text = !canProduce ? string.Empty : !fed
                    ? (maturity > 0 ? Translate($"Matures in {Math.Ceiling(maturity)}s", $"Madura en {Math.Ceiling(maturity)} s") : Translate("Needs feed", "Necesita alimento"))
                    : remaining > 0 ? Translate($"Ready in {Math.Ceiling(remaining)}s", $"Listo en {Math.Ceiling(remaining)} s") : Translate("Ready to collect", "Listo para recoger");
                int health = row.Animal.Health ?? 80;
                if (row.Animal.Health.HasValue) row.Status.text += Translate($" · Health {health}%", $" · Salud {health}%");
                row.Treat.style.display = livestock.TreatmentPrice > 0 && health < 80
                    ? DisplayStyle.Flex : DisplayStyle.None;
                row.Treat.text = Translate($"Vet treatment · {livestock.TreatmentPrice} coins", $"Tratamiento veterinario · {livestock.TreatmentPrice} monedas");
                row.Treat.SetEnabled(canAct && farm.Wallet.Coins >= livestock.TreatmentPrice);
                if (fed && row.Animal.AutomatedCycle) row.Status.text += Translate(" · Auto-collect", " · Recogida automática");
                if (fed && row.Animal.Watered) row.Status.text += Translate(" · Watered", " · Con agua");
                row.Water.style.display = canProduce && fed && remaining > 0 && !row.Animal.Watered
                    ? DisplayStyle.Flex : DisplayStyle.None;
                row.Water.SetEnabled(canAct);
                row.Action.style.display = canProduce ? DisplayStyle.Flex : DisplayStyle.None;
                int feedCost = AnimalFeedCost(row.Animal.Species);
                int bonus = (row.Animal.Watered && health >= 50 ? 1 : 0) + ((row.Animal.Traits?.Yield ?? 0) >= 3 ? 1 : 0);
                row.Action.text = fed ? Translate($"Collect {feedCost + bonus}", $"Recoger {feedCost + bonus}") : Translate($"Feed · {feedCost} wheat", $"Alimentar · {feedCost} de trigo");
                row.Action.SetEnabled(canAct && (fed ? remaining <= 0 : maturity <= 0 && farm.Inventory.Wheat >= feedCost));
                bool canProcess = CanProcessAnimal(livestock, row.Animal);
                row.Process.style.display = canProcess ? DisplayStyle.Flex : DisplayStyle.None;
                if (canProcess)
                {
                    int units = processor.Yields[row.Animal.Species];
                    row.Process.text = pendingProcessing == row.Animal.AnimalId
                        ? Translate($"Confirm removal from herd · {units} meat", $"Confirmar retirada del rebaño · {units} de carne") : Translate($"Process animal · {units} meat", $"Procesar animal · {units} de carne");
                    row.Process.SetEnabled(canAct);
                }
            }
        }

        private void RebuildAnimalRows(FarmAnimal[] animals)
        {
            Guid? previousFirst = AnimalAt(displayedAnimals, firstParent.index)?.AnimalId;
            Guid? previousSecond = AnimalAt(displayedAnimals, secondParent.index)?.AnimalId;
            Guid? selectedAnimal = AnimalAt(pedigreeAnimals, pedigreeAnimal.index)?.AnimalId;
            displayedAnimals = animals;
            animalAncestry.Clear();
            var roster = new Dictionary<Guid, FarmAnimal>();
            var familyRecords = new List<FarmAnimal>(animals);
            if (farm.Livestock.ProcessedAnimals != null) familyRecords.AddRange(farm.Livestock.ProcessedAnimals);
            pedigreeAnimals = familyRecords.ToArray();
            foreach (FarmAnimal animal in pedigreeAnimals) roster.Add(animal.AnimalId, animal);
            if (pendingProcessing.HasValue && !Array.Exists(animals, animal => animal.AnimalId == pendingProcessing))
                pendingProcessing = null;
            foreach (FarmAnimal animal in animals)
            {
                var ancestors = new HashSet<Guid>();
                RecordAncestors(animal.AnimalId, roster, ancestors);
                animalAncestry.Add(animal.AnimalId, ancestors);
            }
            pedigreeAnimal.choices = new List<string>(Array.ConvertAll(pedigreeAnimals, animal => AnimalLabel(animal) + (animal.ProcessedAt.HasValue ? " · Processed" : "")));
            int selectedIndex = Array.FindIndex(pedigreeAnimals, animal => animal.AnimalId == selectedAnimal);
            pedigreeAnimal.SetValueWithoutNotify(pedigreeAnimals.Length == 0
                ? null : pedigreeAnimal.choices[Math.Max(0, selectedIndex)]);
            pedigreePanel.style.display = pedigreeAnimals.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            RenderPedigree();
            SetParentChoices(animals, previousFirst, previousSecond);
            animalList.Clear();
            animalRows.Clear();
            foreach (FarmAnimal animal in animals)
            {
                animalList.Add(new Label(AnimalLabel(animal)));
                var state = new Label();
                var action = new Button(() => CareForAnimal(animal));
                var water = new Button(() => WaterAnimal(animal)) { text = Translate("Water", "Dar agua") };
                animalList.Add(state);
                animalList.Add(action);
                animalList.Add(water);
                var treat = new Button(() => TreatAnimal(animal));
                animalList.Add(treat);
                var process = new Button(() => ProcessAnimal(animal));
                animalList.Add(process);
                animalRows.Add((animal, state, action, water, treat, process));
            }
        }

        private void RenderPedigree()
        {
            pedigreeTree.Clear();
            FarmAnimal selected = AnimalAt(pedigreeAnimals, pedigreeAnimal.index);
            if (selected == null) return;

            var roster = new Dictionary<Guid, FarmAnimal>();
            foreach (FarmAnimal animal in pedigreeAnimals) roster.Add(animal.AnimalId, animal);

            if (selected.BornAt.HasValue) pedigreeTree.Add(new Label($"Born {selected.BornAt.Value:yyyy-MM-dd} UTC"));
            if (selected.PurchasePrice.HasValue && selected.PurchasePrice.Value > 0)
                pedigreeTree.Add(new Label($"Purchase price · {selected.PurchasePrice.Value} coins"));
            pedigreeTree.Add(new Label($"Products collected · {selected.ProducedUnits}"));
            if (selected.ProductionTrait > 0)
                pedigreeTree.Add(new Label($"Inherited trait · {selected.ProductionTrait * 2.5:0.#}% shorter production cycle"));
            if (selected.Traits != null)
            {
                AnimalTraits traits = selected.Traits;
                pedigreeTree.Add(new Label($"Inherited traits · Yield {traits.Yield}/4 · Growth {traits.Growth}/4"));
                pedigreeTree.Add(new Label($"Resistance {traits.Resistance}/4 · Temperament {traits.Temperament}/4"));
            }
            AddPedigreeBranch(pedigreeTree, roster, new HashSet<Guid>(), selected.AnimalId, null);
            foreach (FarmAnimal animal in pedigreeAnimals)
            {
                if (animal.MotherId == selected.AnimalId || animal.FatherId == selected.AnimalId)
                    pedigreeTree.Add(new Label($"Offspring · {AnimalLabel(animal)}"));
            }
        }

        private static void AddPedigreeBranch(VisualElement container, Dictionary<Guid, FarmAnimal> roster,
            HashSet<Guid> shown, Guid id, string relationship)
        {
            string prefix = relationship == null ? string.Empty : $"{relationship} · ";
            if (!roster.TryGetValue(id, out FarmAnimal animal))
            {
                container.Add(new Label($"{prefix}{ShortAnimalId(id)} · Record unavailable"));
                return;
            }

            string heading = prefix + AnimalLabel(animal);
            if (!shown.Add(id))
            {
                container.Add(new Label($"{heading} · Already shown"));
                return;
            }

            if (!animal.MotherId.HasValue && !animal.FatherId.HasValue)
            {
                container.Add(new Label($"{heading} · No recorded parents"));
                return;
            }

            var branch = new Foldout { text = heading, value = relationship == null };
            container.Add(branch);
            if (animal.MotherId.HasValue)
                AddPedigreeBranch(branch, roster, shown, animal.MotherId.Value, "Mother");
            if (animal.FatherId.HasValue)
                AddPedigreeBranch(branch, roster, shown, animal.FatherId.Value, "Father");
        }

        private static void RecordAncestors(Guid id, Dictionary<Guid, FarmAnimal> roster, HashSet<Guid> ancestors)
        {
            if (!ancestors.Add(id) || !roster.TryGetValue(id, out FarmAnimal animal)) return;
            if (animal.MotherId.HasValue) RecordAncestors(animal.MotherId.Value, roster, ancestors);
            if (animal.FatherId.HasValue) RecordAncestors(animal.FatherId.Value, roster, ancestors);
        }

        private double AnimalMaturityRemaining(FarmAnimal animal, double elapsed) =>
            animal.MatureAt.HasValue ? (animal.MatureAt.Value - farm.ServerTime).TotalSeconds - elapsed : 0;

        private int AnimalSalePrice(string product)
        {
            var prices = farm?.Livestock?.ProductPrices;
            return prices != null && prices.TryGetValue(product, out int price) ? price : 0;
        }

        private int AnimalStock(string product) => farm.Inventory.Count(product);

        private void RenderAnimalSale(Button button, string product, bool canAct)
        {
            int price = AnimalSalePrice(product);
            button.style.display = price > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (price <= 0) return;
            button.text = $"Sell {product} · {price} coins";
            button.SetEnabled(canAct && AnimalStock(product) > 0);
        }

        private void SellAnimalProduct(string product)
        {
            if (busy || reloadRequired || pending != null || AnimalSalePrice(product) <= 0 || AnimalStock(product) <= 0) return;
            pending = product == "meat" ? FarmCommand.SellMeat(farm.Revision)
                : product == "wool" ? FarmCommand.SellWool(farm.Revision)
                : FarmCommand.SellAnimalProduct(farm.Revision, product == "milk");
            StartCoroutine(Run(pending));
        }

        private void BuyAnimal(string species)
        {
            FarmLivestock livestock = farm?.Livestock;
            if (busy || reloadRequired || pending != null || livestock == null || farm.Wallet == null || !CanHouseAnimal(species) ||
                livestock.Animals.Length + (livestock.Breeding == null ? 0 : 1) >= livestock.Capacity ||
                !livestock.Prices.TryGetValue(species, out int price) || price <= 0 || farm.Wallet.Coins < price)
                return;

            pending = FarmCommand.BuyAnimal(farm.Revision, species);
            StartCoroutine(Run(pending));
        }

        private void BuildMeatProcessor()
        {
            FarmMeatProcessor processor = farm?.Livestock?.Processor;
            if (busy || reloadRequired || pending != null || processor == null || processor.Owned ||
                farm.Expansion?.Owned != true || farm.Wallet.Coins < processor.Price) return;
            pending = FarmCommand.BuildMeatProcessor(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private bool CanProcessAnimal(FarmLivestock livestock, FarmAnimal animal) =>
            livestock?.Processor?.Owned == true && livestock.Processor.Yields?.ContainsKey(animal.Species) == true &&
            !animal.ProductReadyAt.HasValue && AnimalMaturityRemaining(animal, FarmElapsedSeconds) <= 0 &&
            livestock.Breeding?.MotherId != animal.AnimalId && livestock.Breeding?.FatherId != animal.AnimalId;

        private void ProcessAnimal(FarmAnimal animal)
        {
            if (busy || reloadRequired || pending != null || !CanProcessAnimal(farm?.Livestock, animal)) return;
            if (pendingProcessing != animal.AnimalId)
            {
                pendingProcessing = animal.AnimalId;
                return;
            }
            pendingProcessing = null;
            pending = FarmCommand.ProcessAnimal(farm.Revision, animal.AnimalId);
            StartCoroutine(Run(pending));
        }

        private void TreatAnimal(FarmAnimal animal)
        {
            int price = farm?.Livestock?.TreatmentPrice ?? 0;
            if (busy || reloadRequired || pending != null || price <= 0 ||
                (animal.Health ?? 80) >= 80 || (farm.Wallet?.Coins ?? 0) < price) return;
            pending = FarmCommand.TreatAnimal(farm.Revision, animal.AnimalId);
            StartCoroutine(Run(pending));
        }

        private void WaterAnimal(FarmAnimal animal)
        {
            if (busy || reloadRequired || pending != null || farm?.Livestock == null || animal.Watered ||
                !animal.ProductReadyAt.HasValue ||
                (animal.ProductReadyAt.Value - farm.ServerTime).TotalSeconds <= FarmElapsedSeconds) return;

            pending = FarmCommand.WaterAnimal(farm.Revision, animal.AnimalId);
            StartCoroutine(Run(pending));
        }

        private void CareForAnimal(FarmAnimal animal)
        {
            if (busy || reloadRequired || pending != null || farm?.Livestock == null ||
                !farm.Inventory.Milk.HasValue || !farm.Inventory.Eggs.HasValue) return;

            bool collect = animal.ProductReadyAt.HasValue;
            double elapsed = FarmElapsedSeconds;
            if (!collect && (farm.Inventory.Wheat < AnimalFeedCost(animal.Species) || AnimalMaturityRemaining(animal, elapsed) > 0)) return;
            if (collect && (animal.ProductReadyAt.Value - farm.ServerTime).TotalSeconds >
                FarmElapsedSeconds) return;
            pending = FarmCommand.CareForAnimal(farm.Revision, animal.AnimalId, collect);
            StartCoroutine(Run(pending));
        }

        private int AvailableHousing(FarmLivestock livestock, string species)
        {
            if (livestock.Housing == null || !livestock.Housing.TryGetValue(species, out AnimalHousing shelter))
                return livestock.Capacity;
            int used = 0;
            foreach (FarmAnimal animal in livestock.Animals)
            {
                if (animal.Species != species) continue;
                used++;
                if (livestock.Breeding?.MotherId == animal.AnimalId) used++;
            }
            return Math.Max(0, shelter.Capacity - used);
        }

        private void RenderHatchery(FarmHatchery hatchery, bool canAct)
        {
            buildHatchery.style.display = hatchery != null && !hatchery.Owned && farm.Expansion?.Owned == true
                ? DisplayStyle.Flex : DisplayStyle.None;
            mixPoultryFeed.style.display = hatchery?.Owned == true ? DisplayStyle.Flex : DisplayStyle.None;
            if (hatchery == null) return;
            buildHatchery.text = Translate($"Build hatchery · {hatchery.Price} coins", $"Construir incubadora · {hatchery.Price} monedas");
            buildHatchery.SetEnabled(canAct && farm.Wallet.Coins >= hatchery.Price);
            if (HasManufacturedFeed())
                mixPoultryFeed.text = $"Load 2 feed mill rations ({hatchery.Feed}/{hatchery.FeedLimit})";
            else mixPoultryFeed.text = $"Mix poultry feed ({hatchery.Feed}/{hatchery.FeedLimit}) · 1 corn, barley and soybean each";
            mixPoultryFeed.SetEnabled(canAct && CanMixFeed(hatchery));
        }

        private void RefreshPoultryAutomation()
        {
            FarmLivestock livestock = farm?.Livestock;
            if (session?.SignedIn != true || busy || reloadRequired || pending != null ||
                livestock?.Hatchery?.Owned != true) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextPoultryRefresh || FarmElapsedSeconds < 8) return;
            foreach (FarmAnimal animal in livestock.Animals)
            {
                if (!UsesHatchery(animal.Species)) continue;
                bool ready = animal.AutomatedCycle && animal.ProductReadyAt.HasValue &&
                    (animal.ProductReadyAt.Value - farm.ServerTime).TotalSeconds <= FarmElapsedSeconds;
                bool canStart = livestock.Hatchery.Feed > 0 && !animal.ProductReadyAt.HasValue &&
                    AnimalMaturityRemaining(animal, FarmElapsedSeconds) <= 0;
                if (!ready && !canStart) continue;
                nextPoultryRefresh = now + 8;
                StartCoroutine(Run(null));
                return;
            }
        }

        private bool CanMixFeed(FarmHatchery hatchery) =>
            hatchery?.Owned == true && hatchery.Feed + 2 <= hatchery.FeedLimit &&
            (HasManufacturedFeed() || (farm.Inventory.Count("corn") > 0 && farm.Inventory.Count("barley") > 0 &&
                farm.Inventory.Count("soybean") > 0));

        private bool HasManufacturedFeed() =>
            farm?.Industry?.Stock != null && farm.Industry.Stock.TryGetValue("animal_feed", out int stock) && stock >= 2;

        private void RunHatcheryCommand(bool mix)
        {
            FarmHatchery hatchery = farm?.Livestock?.Hatchery;
            if (busy || reloadRequired || pending != null || hatchery == null) return;
            if (mix ? !CanMixFeed(hatchery) :
                hatchery.Owned || farm.Expansion?.Owned != true || farm.Wallet.Coins < hatchery.Price) return;
            pending = mix ? FarmCommand.QueuePoultryFeed(farm.Revision) : FarmCommand.BuildHatchery(farm.Revision);
            StartCoroutine(Run(pending));
        }

        private bool CanHouseAnimal(string species) =>
            species == "goat" || species == "chicken" || farm?.Expansion?.Owned == true;

        private static int AnimalFeedCost(string species) => species == "cow" || species == "buffalo" ? 2 : 1;

        private static string SpeciesLabel(string species) =>
            string.IsNullOrEmpty(species) ? "Animal" : char.ToUpperInvariant(species[0]) + species.Substring(1);
    }
}
