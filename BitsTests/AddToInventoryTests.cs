using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NUnit.Framework;
using BitsEFClasses.Models;

namespace BitsTests
{
    // Tests for the "Add Ingredients to Inventory" use case.
    // The mockup needs: a list of ingredients (with unit type and on-hand quantity),
    // a list of suppliers, one ingredient's details and delivery history, and the
    // ability to save a new delivery (ingredient_inventory_addition).
    //
    // Tests that write to the database run inside a transaction that is rolled back
    // in TearDown, so the bits data is unchanged after each test.
    [TestFixture]
    public class AddToInventoryTests
    {
        private BitsContext dbContext = null!;
        private IDbContextTransaction transaction = null!;

        // Known values from bitsDataFromExport1106.sql
        private const int CandiSugarId = 204;          // "Candi Sugar, Dark", unit type weight
        private const int MalteuropSupplierId = 2;     // "Malteurop Malting Company"

        [SetUp]
        public void SetUp()
        {
            dbContext = new BitsContext();
            transaction = dbContext.Database.BeginTransaction();
        }

        [TearDown]
        public void TearDown()
        {
            transaction.Rollback();
            transaction.Dispose();
            dbContext.Dispose();
        }

        // Fills the Ingredient drop-down: every ingredient, sorted by name, with its unit type.
        [Test]
        public void GetAllIngredientsTest()
        {
            List<Ingredient> ingredients = dbContext.Ingredients
                .Include(i => i.UnitType)
                .OrderBy(i => i.Name)
                .ToList();

            Assert.That(ingredients.Count, Is.EqualTo(1149));
            Assert.That(ingredients[0].Name, Is.EqualTo("Abbaye Belgian"));
            Assert.That(ingredients.All(i => i.UnitType != null), Is.True);
            PrintAll(ingredients.Take(10));
        }

        // Fills the Supplier drop-down: every supplier, sorted by name.
        [Test]
        public void GetAllSuppliersTest()
        {
            List<Supplier> suppliers = dbContext.Suppliers
                .OrderBy(s => s.Name)
                .ToList();

            Assert.That(suppliers.Count, Is.EqualTo(6));
            Assert.That(suppliers[0].Name, Is.EqualTo("BSG Craft Brewing"));
        }

        // Shows one ingredient after it's picked: name, unit, on-hand quantity,
        // and its delivery history with supplier names.
        [Test]
        public void GetIngredientByPKWithDeliveryHistoryTest()
        {
            Ingredient? ingredient = dbContext.Ingredients
                .Include(i => i.UnitType)
                .Include(i => i.IngredientInventoryAdditions)
                    .ThenInclude(a => a.Supplier)
                .SingleOrDefault(i => i.IngredientId == CandiSugarId);

            Assert.That(ingredient, Is.Not.Null);
            Assert.That(ingredient!.Name, Is.EqualTo("Candi Sugar, Dark"));
            Assert.That(ingredient.UnitType.Name, Is.EqualTo("weight"));
            Assert.That(ingredient.OnHandQuantity, Is.GreaterThan(0));

            Assert.That(ingredient.IngredientInventoryAdditions.Count, Is.EqualTo(1));
            IngredientInventoryAddition delivery = ingredient.IngredientInventoryAdditions.First();
            Assert.That(delivery.Supplier.Name, Is.EqualTo("Malteurop Malting Company"));
            Assert.That(delivery.Quantity, Is.EqualTo(0.453592).Within(0.000001));
            Console.WriteLine($"{ingredient.Name}: {ingredient.OnHandQuantity} ({ingredient.UnitType.Name}) on hand");
        }

        // Saves a delivery. The AFTER INSERT trigger on ingredient_inventory_addition
        // should add the quantity to the ingredient's on_hand_quantity, and the app
        // updates the ingredient's unit cost to the most recent cost.
        [Test]
        public void AddInventoryAdditionTest()
        {
            Ingredient ingredient = dbContext.Ingredients.Find(CandiSugarId)!;
            double onHandBefore = ingredient.OnHandQuantity;

            IngredientInventoryAddition delivery = new IngredientInventoryAddition
            {
                IngredientId = CandiSugarId,
                SupplierId = MalteuropSupplierId,
                TransactionDate = DateTime.Now,   // received date
                Quantity = 2.5,
                QuantityRemaining = 2.5,          // nothing used from this delivery yet
                UnitCost = 3.25m
            };
            dbContext.IngredientInventoryAdditions.Add(delivery);
            ingredient.UnitCost = 3.25m;
            dbContext.SaveChanges();

            Assert.That(delivery.IngredientInventoryAdditionId, Is.GreaterThan(0));

            // The trigger changed the row in the database, not the tracked object,
            // so reload the ingredient to see the new on-hand quantity.
            dbContext.Entry(ingredient).Reload();
            Assert.That(ingredient.OnHandQuantity, Is.EqualTo(onHandBefore + 2.5).Within(0.000001));
            Assert.That(ingredient.UnitCost, Is.EqualTo(3.25m));
        }

        private void PrintAll(IEnumerable<Ingredient> ingredients)
        {
            foreach (Ingredient i in ingredients)
                Console.WriteLine($"{i.IngredientId} {i.Name} - {i.OnHandQuantity} ({i.UnitType?.Name})");
        }
    }
}
