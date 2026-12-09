using System;
using System.Collections.Generic;
using FarmLand.Empire.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace FarmLand.Empire.Prototype
{
    public sealed partial class StarterFarmScreen
    {
        private Foldout breedingPanel;
        private DropdownField firstParent;
        private DropdownField secondParent;
        private Label breedingStatus;
        private Button breedingAction;

        private void BuildBreedingPanel()
        {
            breedingPanel = new Foldout { text = "Breeding", value = false };
            BindLabel(value => breedingPanel.text = value, "Breeding", "Cría");
            livestockPanel.Add(breedingPanel);
            firstParent = new DropdownField { label = "First parent" };
            secondParent = new DropdownField { label = "Second parent" };
            breedingPanel.Add(firstParent);
            breedingPanel.Add(secondParent);
            breedingStatus = new Label();
            breedingStatus.style.whiteSpace = WhiteSpace.Normal;
            breedingPanel.Add(breedingStatus);
            breedingAction = new Button(SubmitBreeding);
            breedingPanel.Add(breedingAction);
        }

        private void SetParentChoices(FarmAnimal[] animals, Guid? previousFirst, Guid? previousSecond)
        {
            var labels = new List<string>();
            foreach (FarmAnimal animal in animals) labels.Add(AnimalLabel(animal));
            firstParent.choices = labels;
            secondParent.choices = new List<string>(labels);
            int first = Array.FindIndex(animals, animal => animal.AnimalId == previousFirst);
            int second = Array.FindIndex(animals, animal => animal.AnimalId == previousSecond);
            firstParent.index = first >= 0 ? first : animals.Length > 0 ? 0 : -1;
            secondParent.index = second >= 0 ? second : animals.Length > 1 ? 1 : -1;
        }

        private void RenderBreeding(FarmLivestock livestock, double elapsed, bool canAct)
        {
            bool supported = livestock.Breeding != null ||
                (livestock.Animals.Length > 0 && !string.IsNullOrEmpty(livestock.Animals[0].Sex));
            breedingPanel.style.display = supported ? DisplayStyle.Flex : DisplayStyle.None;
            if (!supported) return;

            FarmBreeding breeding = livestock.Breeding;
            DisplayStyle parentDisplay = breeding == null ? DisplayStyle.Flex : DisplayStyle.None;
            firstParent.style.display = parentDisplay;
            secondParent.style.display = parentDisplay;
            if (breeding != null)
            {
                double remaining = (breeding.ReadyAt - farm.ServerTime).TotalSeconds - elapsed;
                string parents = $"{ShortAnimalId(breeding.MotherId)} and {ShortAnimalId(breeding.FatherId)}";
                breedingStatus.text = remaining > 0 ? $"{parents} · Ready in {Math.Ceiling(remaining)}s"
                    : $"{parents} · Offspring ready";
                bool poultry = Array.Exists(livestock.Animals,
                    animal => animal.AnimalId == breeding.MotherId && UsesHatchery(animal.Species));
                breedingAction.text = poultry ? "Collect chick" : "Collect offspring";
                breedingAction.SetEnabled(canAct && remaining <= 0);
                return;
            }

            string problem = PairProblem(livestock, elapsed);
            breedingStatus.text = problem ?? "This pair is ready to breed.";
            breedingAction.text = UsesHatchery(AnimalAt(displayedAnimals, firstParent.index)?.Species)
                ? "Incubate · 1 egg" : "Start breeding";
            breedingAction.SetEnabled(canAct && problem == null);
        }

        private string PairProblem(FarmLivestock livestock, double elapsed)
        {
            if (!HasProgressionUnlock("livestock")) return "Breeding unlocks at level 2.";
            if (livestock.Animals.Length < 2) return "Buy two animals of the same species.";
            if (livestock.Animals.Length >= livestock.Capacity) return "The livestock pen is full.";
            FarmAnimal first = AnimalAt(displayedAnimals, firstParent.index);
            FarmAnimal second = AnimalAt(displayedAnimals, secondParent.index);
            if (first == null || second == null || first.AnimalId == second.AnimalId ||
                first.Species != second.Species || first.Sex == second.Sex ||
                string.IsNullOrEmpty(first.Sex) || string.IsNullOrEmpty(second.Sex))
                return "Select two animals of the same species and opposite sexes.";

            if (AnimalMaturityRemaining(first, elapsed) > 0 || AnimalMaturityRemaining(second, elapsed) > 0)
                return "Both animals must mature.";
            if ((first.Health ?? 80) + (first.Traits?.Temperament ?? 0) * 2 < 50 ||
                (second.Health ?? 80) + (second.Traits?.Temperament ?? 0) * 2 < 50)
                return "Both animals need better breeding condition.";
            if (animalAncestry[first.AnimalId].Overlaps(animalAncestry[second.AnimalId]))
                return "Choose animals without shared ancestry.";
            if (AvailableHousing(livestock, first.Species) <= 0) return "This species needs a free shelter space.";
            if (first.Species == "duck" && livestock.Hatchery?.Owned != true) return "Build a hatchery to incubate duck eggs.";
            if (UsesHatchery(first.Species) && farm.Inventory.Eggs.GetValueOrDefault() < 1)
                return "Collect an egg to start incubation.";
            return null;
        }

        private void SubmitBreeding()
        {
            FarmLivestock livestock = farm?.Livestock;
            if (busy || reloadRequired || pending != null || livestock == null) return;
            double elapsed = FarmElapsedSeconds;
            if (livestock.Breeding != null)
            {
                if ((livestock.Breeding.ReadyAt - farm.ServerTime).TotalSeconds > elapsed) return;
                pending = FarmCommand.CollectOffspring(farm.Revision);
            }
            else
            {
                if (PairProblem(livestock, elapsed) != null) return;
                pending = FarmCommand.StartBreeding(farm.Revision,
                    displayedAnimals[firstParent.index].AnimalId, displayedAnimals[secondParent.index].AnimalId);
            }
            StartCoroutine(Run(pending));
        }

        private static FarmAnimal AnimalAt(FarmAnimal[] animals, int index) =>
            animals != null && index >= 0 && index < animals.Length ? animals[index] : null;

        private static string ShortAnimalId(Guid id) => id.ToString("N").Substring(0, 8);

        private static string AnimalLabel(FarmAnimal animal) =>
            $"{SpeciesLabel(animal.Species)}{(string.IsNullOrEmpty(animal.Sex) ? "" : $" · {animal.Sex}")} · {ShortAnimalId(animal.AnimalId)}";
        private static bool UsesHatchery(string species) => species == "chicken" || species == "duck";
    }
}
