using System.Numerics;
using ChMickair.Sim;
using NUnit.Framework;

// Sac plein et abandon sur place : un objet laissé reste au sol (ramassable plus tard, pas tout de suite) ;
// un sac plein laisse l'objet au sol et le dit ; un objet abandonné survit à la sauvegarde.
namespace ChMickair.Sim.Tests
{
    [Category("Sac")]
    public class ItemDropTests
    {
        static RegionData Region => TestData.Region;

        static Inventory Full()
        {
            var inv = new Inventory { Mode = InventoryMode.Backpack };
            while (inv.Add("water")) { }
            inv.Add("cord");
            inv.Add("bar");
            return inv;
        }

        [Test]
        public void Drop_StaysOnTheGround_NotPickedUpWhileStanding_ButBackLater()
        {
            var items = new WorldItems(Region, 7, null);
            var inv = new Inventory { Mode = InventoryMode.Backpack };
            inv.Add("battery");
            var p = items.Spawns[0].Pos;
            var s = items.Drop("battery", p, inv);
            Assert.That(s, Is.Not.Null);
            Assert.That(inv.Count("battery"), Is.EqualTo(0), "l'objet n'est plus dans le sac");
            Assert.That(inv.Dropped.Count, Is.EqualTo(1));
            Assert.That(items.Pickup(p, 100, inv), Does.Not.Contain("battery"), "pas repris tout de suite");
            var away = new Vector3(p.X + 10f, p.Y, p.Z);
            Assert.That(items.Pickup(away, 101, inv), Does.Not.Contain("battery"));
            var back = items.Pickup(p, 102, inv);
            Assert.That(back, Does.Contain("battery"), "ramassable plus tard");
            Assert.That(inv.Count("battery"), Is.EqualTo(1));
            Assert.That(inv.Dropped.Count, Is.EqualTo(0));
            Assert.That(s.Gone, Is.True);
        }

        [Test]
        public void FullBag_SaysFull_LeavesTheItemOnTheGround_AndAbandonMakesRoom()
        {
            var items = new WorldItems(Region, 7, null);
            var inv = Full();
            var other = new Inventory { Mode = InventoryMode.Backpack };
            other.Add("battery");
            var p = items.Spawns[0].Pos;
            items.Drop("battery", p, other);
            var away = new Vector3(p.X + 10f, p.Y, p.Z);
            items.Pickup(away, 1, inv);
            var got = items.Pickup(p, 2, inv);
            Assert.That(got, Does.Contain("full:battery"), "sac plein : « Sac plein »");
            Assert.That(items.FullAt(p, 2, inv), Is.EqualTo("battery"));
            Assert.That(items.Spawns[items.Spawns.Count - 1].Gone, Is.False, "l'objet reste au sol");

            // On abandonne une gourde ici : la place est libre, la batterie se prend.
            items.Drop("water", away, inv);
            var again = items.Pickup(p, 3, inv);
            Assert.That(again, Does.Contain("battery"));
        }

        [Test]
        public void DroppedItems_SurviveSaveAndReload()
        {
            var items = new WorldItems(Region, 7, null);
            var inv = new Inventory { Mode = InventoryMode.Simple };
            inv.Add("cord");
            var p = items.Spawns[0].Pos;
            items.Drop("cord", p, inv);
            var back = new Inventory();
            Assert.That(back.FromJson(inv.ToJson()), Is.True);
            Assert.That(back.Dropped.Count, Is.EqualTo(1));
            var fresh = new WorldItems(Region, 7, null);
            var s = fresh.AddDroppedSpawn(back.Dropped[0]);
            Assert.That(fresh.IsAvailable(s, 0, back), Is.True, "l'objet abandonné est toujours au sol après relecture");
        }

        [Test]
        public void Collection_DroppedThenPickedUp_IsNotDuplicated()
        {
            var items = new WorldItems(Region, 7, null);
            var inv = new Inventory { Mode = InventoryMode.Simple };
            inv.Add("edelweiss");
            var p = items.Spawns[0].Pos;
            var s = items.Drop("edelweiss", p, inv);
            Assert.That(items.IsAvailable(s, 0, inv), Is.True);
            items.Pickup(new Vector3(p.X + 10f, p.Y, p.Z), 1, inv);   // on s'éloigne, puis on revient
            items.Pickup(p, 1, inv);
            Assert.That(inv.Count("edelweiss"), Is.EqualTo(1));
            Assert.That(items.IsAvailable(s, 2, inv), Is.False, "déjà repris : une seule fois");
        }
    }
}
