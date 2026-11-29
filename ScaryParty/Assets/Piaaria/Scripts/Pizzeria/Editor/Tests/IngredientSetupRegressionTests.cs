using NUnit.Framework;
using UnityEngine;
using ScaryParty.Pizzeria.Domain.Definitions;
using ScaryParty.Pizzeria.Domain.Models;
using ScaryParty.Pizzeria.Domain.Services;
using ScaryParty.Pizzeria.Domain.Types;
using ScaryParty.Pizzeria.Presentation;

namespace ScaryParty.Pizzeria.Editor.Tests
{
    public class IngredientSetupRegressionTests
    {
        [Test]
        public void MissingHamProfileDoesNotReturnMushroomProfile()
        {
            var catalog = ScriptableObject.CreateInstance<ItemPresentationCatalog>();
            var mushroom = ScriptableObject.CreateInstance<ItemPresentationProfile>();
            try
            {
                mushroom.definitionId = 8;
                mushroom.category = ItemCategory.Topping;
                catalog.profiles.Add(mushroom);
                Assert.That(catalog.FindProfile(ItemCategory.Topping, 42, false, false), Is.Null);
                Assert.That(catalog.FindProfile(ItemCategory.Topping, 8, false, false), Is.SameAs(mushroom));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(mushroom);
            }
        }

        [TestCase(false, false, ProcessingStage.Prepared)]
        [TestCase(true, false, ProcessingStage.Raw)]
        [TestCase(false, true, ProcessingStage.Raw)]
        public void DispensedIngredientRespectsPreparationAndLegacyProcesses(bool requiresPrep, bool legacyProcess, ProcessingStage expected)
        {
            var state = new PizzeriaState();
            var catalog = new DefinitionCatalog();
            catalog.RegisterIngredient(new IngredientData(42, "Presunto", ItemCategory.Topping, requiresPrep));
            if (legacyProcess)
                catalog.RegisterProcess(new ProcessData(42, "Fatiar", 42, ProcessingStage.Raw, 43, ProcessingStage.Prepared, ToolCapability.Slice, 3));
            state.StorageSlots[(5, 42)] = new StorageSlotState(5, 42, 20, 30);
            var result = TransferService.DispenseFromStorage(state, catalog, 5, 42, 1, HandSlotIndex.Left);
            Assert.That(result.Success, Is.True);
            Assert.That(state.Items[result.Value].PrepStage, Is.EqualTo(expected));
            Assert.That(state.StorageSlots[(5, 42)].Quantity, Is.EqualTo(19));
        }
    }
}
