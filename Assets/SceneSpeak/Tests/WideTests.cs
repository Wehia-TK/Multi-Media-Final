using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SceneSpeak.Core;

namespace SceneSpeak.Tests
{
    /// <summary>Whole cities, roads with lanes, landscape and castles, editing by hand, and sentences the recogniser misheard.</summary>
    public class WideTests
    {
        static SceneEngine Talk(params string[] said) { var e = new SceneEngine(); foreach (var x in said) { var r = e.Execute(x); Assert.IsTrue(r.Ok, x + " => " + r.Message); Sound(e, x); } return e; }
        static void Sound(SceneEngine e, string after) { foreach (var o in e.State.Objects) Assert.IsTrue(SpatialSolver.Valid(e.State, o, e.State.Objects.Where(x => x != o)), $"{o.Name} is in an impossible place after \"{after}\""); }
        static List<SceneObject> All(SceneEngine e, string type) => e.State.Objects.Where(o => o.Type == type).ToList();
        static SceneObject The(SceneEngine e, string type) { var l = All(e, type); Assert.AreEqual(1, l.Count, "one " + type); return l[0]; }

        // ---- no limits ----

        [Test] public void AHundredBuildingsWithCars()
        {
            var e = Talk("build a city with 100 buildings with cars and stuff"); Assert.AreEqual(100, All(e, "building").Count); Assert.GreaterOrEqual(e.State.Objects.Count(o => o.Def.Vehicle), 40); Assert.GreaterOrEqual(All(e, "street").Count, 6);
            foreach (var b in All(e, "building")) Assert.IsTrue(e.State.Objects.Any(p => p.Def.Path && Bounds3.FlatGap(p.Bounds, b.Bounds) < 0.6f), b.Name + " has no walkway");
        }

        [Test] public void ThingsCanStandFarApart() { var e = Talk("add a table", "add a chair", "move the chair 150 meters right", "add 200 trees"); Assert.Greater(The(e, "chair").Position.X, 140); Assert.AreEqual(200, All(e, "tree").Count); }

        [TestCase("make the road 400 meters long", 400)]
        [TestCase("make the road at least 200 meters long", 200)]
        [TestCase("I would like make the roads at least 200 meters long", 200)]
        [TestCase("make the road look like an infinite highway", 500)]
        [TestCase("make the road endless", 500)]
        public void RoadsGoOnForAsLongAsWanted(string text, float metres) => Assert.AreEqual(metres, The(Talk("add a street", "add three buildings along the street", text), "street").Size.X, 1);

        // ---- lanes ----

        [Test] public void EveryVehicleFitsOneLane()
        {
            foreach (var t in Catalog.Types.Values.Where(t => t.Vehicle && t.Id != "airplane" && t.Id != "helicopter" && !t.OffRoad)) Assert.Less(t.Size.X, ObjectType.Lane, t.Id);
            var e = Talk("add a street", "make the road 60 meters long", "add four cars on the road", "add a bus on the road", "add two trucks on the road"); var road = The(e, "street");
            foreach (var v in e.State.Objects.Where(o => o.Def.Vehicle))
            {
                float across = (v.Position - road.Position).Rotated(-road.Yaw).Z, off = Math.Abs(Math.Abs(across) - ObjectType.Lane / 2); Assert.Less(off + v.Size.X / 2, ObjectType.Lane / 2 + 0.01f, v.Name + " hangs over its lane");
            }
        }

        [Test] public void ACrossroadJoinsTheRoadThatIsThere() { var e = Talk("add a street", "add a crossroad"); Assert.AreEqual(4, All(e, "street").Count); Assert.AreEqual(1, All(e, "crossroad").Count); }

        [Test] public void AHillStandsWhereItWasAskedFor() { var e = Talk("add a lake", "add a castle on a hill to the left of the lake"); Assert.Less(The(e, "hill").Position.X, The(e, "lake").Position.X - 20); Assert.AreEqual(The(e, "hill").Id, The(e, "castle").SupportId); }

        [Test] public void ASecondRoadStaysOutOfTheLake() { var e = Talk("add a lake", "add a street", "add another road crossing it"); foreach (var o in e.State.Objects) Assert.IsTrue(SpatialSolver.Valid(e.State, o, e.State.Objects.Where(x => x != o)), o.Name); }

        [Test] public void AFewCarsAreSpreadOverALongRoad() { var e = Talk("add a street", "make the road 60 meters long", "add 6 cars on the road"); var at = e.State.Objects.Where(o => o.Type == "car").Select(o => o.Position.X).ToList(); Assert.AreEqual(6, at.Count); Assert.Greater(at.Max() - at.Min(), 30); }

        [TestCase("make the road a dirt road")] [TestCase("turn the road into a dirt track")] [TestCase("paint the road brown")]
        public void ARoadBecomesADirtTrack(string text) { var e = Talk("add a street", "make the road 60 meters long", text); var r = The(e, "street"); Assert.AreEqual("brown", r.Color); Assert.AreEqual(60, r.Size.X, .1f); }

        [Test] public void AShortRoadGrowsForWhatStandsOnIt() { var e = Talk("add a street", "add a tram on the road", "add ten cars on the road"); var r = The(e, "street"); Assert.Greater(r.Size.X, 14); Assert.AreEqual(r.Id, The(e, "tram").SupportId); Assert.AreEqual(10, All(e, "car").Count); }

        [TestCase("make the road 4 lanes wide", 4, false)]
        [TestCase("add bike lanes to the road", 2, true)]
        [TestCase("make the road 6 lanes with bike lanes", 6, true)]
        [TestCase("make the road wider", 4, false)]
        [TestCase("make the roads 3 times wider and move everything that need moving accordingly", 6, false)]
        public void RoadsGetLanes(string text, int lanes, bool bikes)
        {
            var e = Talk("add a street", "add a building behind the street", "add a building in front of the street", text); var r = The(e, "street");
            Assert.AreEqual(ObjectType.RoadWidth(lanes, bikes), r.Size.Z, 0.01f); Assert.AreEqual(bikes, r.Bikes); foreach (var b in All(e, "building")) Assert.Greater(Bounds3.FlatGap(b.Bounds, r.Bounds), 0);
        }

        // ---- landscape and castles ----

        [TestCase("metro station")] [TestCase("subway station")] [TestCase("lake")] [TestCase("waterfall")] [TestCase("castle")] [TestCase("mountain")] [TestCase("volcano")] [TestCase("river")] [TestCase("dragon")] [TestCase("pirate ship")]
        [TestCase("ferris wheel")] [TestCase("stadium")] [TestCase("coffee shop")] [TestCase("temple")] [TestCase("pagoda")] [TestCase("cottage")] [TestCase("igloo")] [TestCase("treasure chest")] [TestCase("knight")] [TestCase("tram")] [TestCase("sports car")] [TestCase("swimming pool")]
        public void NewThingsAreTheirOwnObjects(string name) { var e = Talk("add a " + name, $"make the {name} a bit bigger", $"rotate the {name}", $"move the {name} 3 meters left"); Assert.AreEqual(1, e.State.Objects.Count); Assert.IsFalse(new[] { "pond", "building", "car", "sailboat", "house", "cabinet", "person", "plant" }.Contains(e.State.Objects[0].Type)); }

        [Test] public void ALakeCarriesShipsAndACastleStandsOnAHill()
        {
            var e = Talk("add a lake", "put a pirate ship on the lake", "add a boat on the lake", "add a waterfall behind the lake", "add a bridge over the lake"); Assert.AreEqual(The(e, "lake").Id, The(e, "pirate ship").SupportId);
            var h = Talk("add a castle on a hill"); Assert.AreEqual(The(h, "hill").Id, The(h, "castle").SupportId); Assert.Greater(The(h, "castle").Position.Y, 5);
        }

        [TestCase("medieval village")] [TestCase("kingdom")] [TestCase("amusement park")] [TestCase("mountain lake")] [TestCase("japanese garden")] [TestCase("pirate cove")] [TestCase("volcano island")] [TestCase("industrial area")] [TestCase("arctic scene")]
        public void NewScenesCanBeBuilt(string name) => Assert.GreaterOrEqual(Talk("build a " + name).State.Objects.Count, 12);

        // ---- what this user said ----

        [Test] public void AnEveningOfRealSentences()
        {
            var e = Talk("build a city", "make it night also in the city make all the buildings have walkways make their road very long as like make it look like an unlimited highway infinite", "all the cars two times smaller", "make the bus smaller", "a little more smaller",
                "walkways are now messed up, fix them and add some coffee shops and kiosks", "Have walkways going up to the shops and kiosks", "Walkways going up to the shop and kiosk and make the kiosk face the street");
            Assert.AreEqual("night", e.State.Time); Assert.AreEqual(8, All(e, "building").Count); Assert.Greater(All(e, "street").Max(r => r.Size.X), 200); Assert.AreEqual(3, All(e, "coffee shop").Count); Assert.AreEqual(3, All(e, "kiosk").Count);
            foreach (var x in All(e, "coffee shop").Concat(All(e, "building"))) Assert.IsTrue(e.State.Objects.Any(p => p.Def.Path && Bounds3.FlatGap(p.Bounds, x.Bounds) < 0.6f), x.Name + " has no walkway");
        }

        [TestCase("Make the load longer", "road")] [TestCase("Make the ropes 200 meters long", "road")] [TestCase("Make the boat 200 meters long", "road")] [TestCase("Make the roots wider", "road")]
        [TestCase("Take the bus smaller", "bus")] [TestCase("Take the cars motors so they can fit on the street", "car")] [TestCase("Half walkways going up to the kiosks", "walkway")] [TestCase("Make the kiosques face the street", "kiosk")] [TestCase("Add bike lions to the road", "road")] [TestCase("I would like make the ropes at least 200 meters long", "road")] [TestCase("Make the boat 200 meters long", "road")] [TestCase("Make the roots 3 times wider", "road")] [TestCase("Walkways going up to the shop and Kursk and make the Kursk face the street", "kiosk")]
        public void MisheardWordsAreRepaired(string heard, string about)
        {
            var e = Talk("add a street", "add three buildings along the street", "add two kiosks", "add a car on the street", "add a bus on the street"); var best = e.BestOf(new List<string> { heard }); StringAssert.Contains(about, best.ToLowerInvariant()); var r = e.Execute(best); Assert.IsTrue(r.Ok, best + " => " + r.Message);
        }

        /// <summary>The repair used to turn any word it didn't know into something in the scene: "army" into "horse", "square" into "watchtower".</summary>
        [TestCase("There should be a city square with a pond")] [TestCase("Make the army face the volcano")] [TestCase("make the army 100 soldiers")] [TestCase("add an army behind the castle")] [TestCase("make the shield bigger")] [TestCase("move the arrow behind the well")]
        [TestCase("make the zombie bigger")] [TestCase("make the unicorn bigger")] [TestCase("make the infantry face the well")] [TestCase("paint the monastery red")] [TestCase("put the police next to the well")]
        public void AnUnknownWordIsNotAMisheardOne(string heard) => Assert.AreEqual(heard, Talk("build a medieval village", "add a castle", "add a volcano", "add a fountain").BestOf(new List<string> { heard }));

        [Test] public void AWordThatSoundsTheSameIsStillRepaired() => StringAssert.Contains("knight", Talk("add a castle").BestOf(new List<string> { "Put a night next to the castle" }));

        [Test] public void AnArmyIsKnightsAndGrowsToANumber()
        {
            var e = Talk("build a medieval village", "add a volcano 100 meters behind the well"); int had = All(e, "knight").Count, horses = All(e, "horse").Count; e.Execute("add an organized army in front of the volcano"); Assert.AreEqual(had + 24, All(e, "knight").Count);
            Assert.IsTrue(e.Execute("Create, make the army 100 soldiers, not only that knight").Ok); Assert.AreEqual(100, All(e, "knight").Count); Assert.IsTrue(e.Execute("make the army 40 soldiers").Ok); Assert.AreEqual(40, All(e, "knight").Count);
            Assert.IsTrue(e.Execute("make the army face the volcano").Ok); Assert.AreEqual(horses, All(e, "horse").Count); Assert.AreEqual(0, RelationChecker.CountOverlaps(e.State));
        }

        [TestCase("There are too many churches, leave only one", "church", 1)] [TestCase("leave only one church", "church", 1)] [TestCase("delete all but one church", "church", 1)] [TestCase("remove all the cottages except two", "cottage", 2)] [TestCase("keep only two cottages", "cottage", 2)]
        public void LeavingOnlyOneTouchesNothingElse(string say, string type, int left)
        {
            var e = Talk("build a medieval village", "add 2 churches behind the well"); int others = e.State.Objects.Count - All(e, type).Count; var r = e.Execute(say); Assert.IsTrue(r.Ok, r.Message); Assert.AreEqual(left, All(e, type).Count); Assert.AreEqual(others, e.State.Objects.Count - left);
        }

        [Test] public void ManyThingsFitAroundSomething()
        {
            var e = Talk("build a medieval village", "add 16 cottages", "add a lake next to the watchtower", "move all the cottages around the lake", "make the cottages face the lake", "surround everything with 40 trees");
            Assert.AreEqual(0, RelationChecker.CountOverlaps(e.State)); var lake = The(e, "lake"); Assert.IsTrue(All(e, "cottage").All(c => Vec3.FlatDistance(c.Position, lake.Position) < 60)); Assert.GreaterOrEqual(All(e, "tree").Count, 40);
            int trees = All(e, "tree").Count; Assert.IsTrue(e.Execute("add a forest around the village").Ok); Assert.AreEqual(trees + 40, All(e, "tree").Count);
        }

        [Test] public void ACitySquareIsNotACity() { var e = Talk("add a city square with a pond"); Assert.AreEqual(1, All(e, "fountain").Count); Assert.AreEqual(1, All(e, "pond").Count); Assert.AreEqual(0, All(e, "building").Count); }

        [Test] public void MissedStepsAreSaidInTheAnswer()
        {
            var e = Talk("add a table"); var r = e.Execute("add a chair; delete the violin; put a car on the table", true); Assert.IsTrue(r.Ok); StringAssert.Contains("couldn't be done", r.Message);
        }

        [TestCase("add a boat")] [TestCase("put a chair next to the castle")] [TestCase("add a mountain")] [TestCase("delete the rope")]
        public void ClearWordsAreNotTouched(string heard) => Assert.AreEqual(heard, Talk("add a street", "add two kiosks", "add a building").BestOf(new List<string> { heard }));

        // ---- by hand ----

        [Test] public void DraggingTakesAlongWhatStandsOnIt()
        {
            var e = Talk("add a table", "put a lamp on the table"); var t = The(e, "table"); Assert.IsTrue(e.Grab(t.Id)); e.Drag(8, 5, 90); Assert.AreEqual(8, The(e, "lamp").Position.X, 0.5f); var r = e.Release(); Assert.IsTrue(r.Ok, r.Message); Sound(e, "drag");
            Assert.AreEqual(8, The(e, "table").Position.X, 0.01f); Assert.AreEqual(90, The(e, "table").Yaw, 0.01f); Assert.AreEqual(The(e, "table").Id, The(e, "lamp").SupportId); e.Execute("undo"); Assert.AreEqual(t.Position.X, The(e, "table").Position.X, 0.01f);
        }

        [Test] public void DroppingOnATakenPlaceGoesBesideIt()
        {
            var e = Talk("add a building", "add a house to the left of the building"); var b = The(e, "building"); e.Grab(The(e, "house").Id); Assert.IsFalse(e.Drag(b.Position.X, b.Position.Z, 0)); var r = e.Release(); Assert.IsTrue(r.Ok); Sound(e, "drop"); StringAssert.Contains("taken", r.Message);
        }

        [Test] public void AWalkwayFollowsItsBuilding()
        {
            var e = Talk("add a street", "add a building behind the street", "add a walkway from the building to the street"); var b = The(e, "building"); e.Grab(b.Id); e.Drag(b.Position.X + 3, b.Position.Z + 2, 0); Assert.IsTrue(e.Release().Ok); Sound(e, "drag"); Assert.Less(Bounds3.FlatGap(The(e, "walkway").Bounds, The(e, "building").Bounds), 0.6f);
        }

        [Test] public void DroppingOnATableOrARoadPutsItThere()
        {
            var e = Talk("add a table", "add a lamp", "add a street", "add a car"); var t = The(e, "table"); e.Grab(The(e, "lamp").Id); e.Drag(t.Position.X, t.Position.Z, 0); Assert.IsTrue(e.Release().Ok); Assert.AreEqual(t.Id, The(e, "lamp").SupportId);
            var s = The(e, "street"); e.Grab(The(e, "car").Id); e.Drag(s.Position.X, s.Position.Z + 1.7f, 90); Assert.IsTrue(e.Release().Ok); Assert.AreEqual(s.Id, The(e, "car").SupportId); Sound(e, "car on the road");
        }

        [Test] public void HeightByHandSlidesABuildingIntoTheGround()
        {
            var e = Talk("add a building"); var b = The(e, "building"); float full = b.Size.Y; Assert.IsTrue(e.Lift(b.Id, -5).Ok); Assert.AreEqual(full - 5, The(e, "building").Size.Y, 0.01f); Assert.AreEqual(0, The(e, "building").Position.Y, 0.001f); Assert.AreEqual(5, The(e, "building").Floors > 0 ? The(e, "building").Floors : 5);
            Assert.IsTrue(e.Lift(b.Id, 9).Ok); Assert.AreEqual(full, The(e, "building").Size.Y, 0.01f); Assert.IsTrue(e.Lift(b.Id, 2.8f).Ok); Assert.AreEqual(full + ObjectType.FloorHeight, The(e, "building").Size.Y, 0.01f); e.Lift(b.Id, -500); Assert.Greater(The(e, "building").Size.Y, 0.2f);
        }

        [TestCase("sink the building 3 meters", 3)] [TestCase("lower the building 4 meters", 4)] [TestCase("push the building 2 meters into the ground", 2)] [TestCase("move the building 5 meters underground", 5)]
        public void SinkingInWords(string text, float deep) { var e = Talk("add a building", text); Assert.AreEqual(deep, The(e, "building").Sunk, 0.01f); e.Execute("raise the building back up"); Assert.AreEqual(0, The(e, "building").Sunk, 0.01f); }

        [Test] public void MakingABuildingTallerNeverMovesItDown() { var e = Talk("add a building", "make the building taller", "make it 20 floors", "make it 3 floors"); Assert.AreEqual(0, The(e, "building").Position.Y, 0.001f); Assert.AreEqual(0, The(e, "building").Sunk); }
    }
}
