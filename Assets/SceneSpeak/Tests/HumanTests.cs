using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SceneSpeak.Core;

namespace SceneSpeak.Tests
{
    /// <summary>Whole conversations, said the way people say them. Every check looks at where things ended up, not only at whether the sentence was accepted.</summary>
    public class HumanTests
    {
        static SceneEngine Talk(params string[] said)
        {
            var e = new SceneEngine();
            foreach (var x in said) { var r = e.Execute(x); Assert.IsTrue(r.Ok, x + " => " + r.Message); Sound(e, x); }
            return e;
        }

        /// <summary>Nothing may overlap or hang in the air after any sentence.</summary>
        static void Sound(SceneEngine e, string after)
        {
            var l = e.State.Objects;
            for (int i = 0; i < l.Count; i++) for (int j = i + 1; j < l.Count; j++) Assert.IsFalse(l[i].Collides(l[j]) && l[i].SupportId != l[j].Id && l[j].SupportId != l[i].Id, $"{l[i].Name} overlaps {l[j].Name} after \"{after}\"");
        }

        static List<SceneObject> All(SceneEngine e, string type) => e.State.Objects.Where(o => o.Type == type).ToList();
        static SceneObject The(SceneEngine e, string type) { var l = All(e, type); Assert.AreEqual(1, l.Count, "one " + type); return l[0]; }
        static bool Clear(SceneEngine e, SceneObject o) => !e.State.Objects.Any(r => r.Def.Road && Bounds3.FlatGap(r.Bounds, o.Bounds) < 0);

        [Test] public void AYardIsBetweenTheHouseAndTheStreet()
        {
            var e = Talk("make me a nice street with some houses", "put a tree in each front yard", "put a bush in every back yard");
            var road = The(e, "street"); foreach (var h in All(e, "house"))
            {
                Assert.IsTrue(All(e, "tree").Any(t => Math.Sign(t.Position.Z - road.Position.Z) == Math.Sign(h.Position.Z - road.Position.Z) && Math.Abs(t.Position.Z) < Math.Abs(h.Position.Z) - 2 && Math.Abs(t.Position.X - h.Position.X) < 2), "tree of " + h.Name);
                Assert.IsTrue(All(e, "bush").Any(t => Math.Sign(t.Position.Z) == Math.Sign(h.Position.Z) && Math.Abs(t.Position.Z) > Math.Abs(h.Position.Z) + 2 && Math.Abs(t.Position.X - h.Position.X) < 2), "bush of " + h.Name);
            }
            Assert.IsTrue(All(e, "tree").All(t => Clear(e, t)));
        }

        [Test] public void ASecondRoadMakesAJunction()
        {
            var e = Talk("add a long road", "put a car on the road", "add another road crossing it"); var hub = The(e, "crossroad"); var roads = All(e, "street");
            Assert.AreEqual(4, roads.Count); foreach (var r in roads) Assert.AreEqual(0, Bounds3.FlatGap(r.Bounds, hub.Bounds), 0.02f, r.Name + " meets the junction");
            Assert.AreEqual(2, roads.Count(r => Math.Abs(Math.Sin(r.Yaw * Math.PI / 180)) > 0.99)); var car = The(e, "car"); Assert.IsTrue(e.State.Find(car.SupportId).Def.Road);
        }

        [Test] public void TrafficSpreadsOverTheArms()
        {
            var e = Talk("add a road", "add another road crossing it", "add a police car and an ambulance on the road", "add 6 cars on the road", "add a bus on the road"); Assert.AreEqual(6, All(e, "car").Count);
            Assert.IsTrue(e.State.Objects.Where(o => o.Def.Vehicle).All(o => o.SupportId != 0 && e.State.Find(o.SupportId).Def.Road)); Assert.GreaterOrEqual(All(e, "car").Select(o => o.SupportId).Distinct().Count(), 2);
        }

        [Test] public void LengthsShadesHeightsAndSmallTurns()
        {
            var e = Talk("create a road 40 meters long", "add a road that is 20 meters long"); Assert.AreEqual(40, All(e, "street")[0].Size.X, 0.1f); Assert.AreEqual(20, All(e, "street")[1].Size.X, 0.1f);
            e = Talk("add a red cube", "make it a bit darker"); Assert.AreEqual("dark red", The(e, "cube").Color); Assert.IsTrue(e.Execute("make it lighter").Ok); Assert.AreEqual("red", The(e, "cube").Color);
            e = Talk("add a cube", "rotate the cube a little"); Assert.AreEqual(15, The(e, "cube").Yaw, 0.1f);
            e = Talk("add a building with 4 floors", "make the building twice as tall"); Assert.AreEqual(8, The(e, "building").Floors); Assert.AreEqual(1, The(e, "building").Scale, 0.01f); Assert.IsTrue(e.Execute("make it shorter").Ok); Assert.AreEqual(6, The(e, "building").Floors);
        }

        [Test] public void TheExampleFromTheBriefInACrowdedScene()
        {
            var e = Talk("add a road", "add a house 6 meters behind the road", "add a red car on the road", "add a table 8 meters in front of the road",
                "move and rotate the house and duplicate it on both sides of the road having a walkway up to each house with streetlights on each side of the walkway");
            Assert.AreEqual(1, All(e, "table").Count, "\"it\" is the house, not the last thing added"); var h = All(e, "house"); Assert.AreEqual(2, h.Count); Assert.Less(h[0].Position.Z * h[1].Position.Z, 0);
            Assert.AreEqual(2, All(e, "walkway").Count); foreach (var w in All(e, "walkway")) Assert.GreaterOrEqual(All(e, "streetlight").Count(l => Vec3.FlatDistance(l.Position, w.Position) < 5), 2);
        }

        [Test] public void CorrectedInTheSameBreath()
        {
            var e = Talk("add a table then no i meant a desk"); The(e, "desk"); Assert.AreEqual(1, e.State.Objects.Count);
            e = Talk("add a table", "add a table then no i meant a desk"); The(e, "desk"); The(e, "table");
        }

        [Test] public void EachMeansTheNewOnes()
        {
            var e = Talk("add a desk", "add a chair", "add 3 desks in a row then put a laptop on every desk and a chair behind each one and paint the chairs blue"); Assert.AreEqual(3, All(e, "laptop").Count); Assert.AreEqual(3, All(e, "chair").Count(c => c.Color == "blue"));
            e = Talk("add a tree", "add 3 trees and paint all the trees yellow"); Assert.AreEqual(4, All(e, "tree").Count(t => t.Color == "yellow"));
            e = Talk("add 3 trees", "make one of the trees red"); Assert.AreEqual(3, All(e, "tree").Count); Assert.AreEqual(1, All(e, "tree").Count(t => t.Color == "red"));
        }

        [Test] public void OneKindOnEachSideOfTheStreet()
        {
            var e = Talk("build a street with shops on one side and houses on the other"); var road = The(e, "street"); int side = Math.Sign(All(e, "shop")[0].Position.Z); Assert.IsTrue(All(e, "shop").All(o => Math.Sign(o.Position.Z) == side) && All(e, "house").All(o => Math.Sign(o.Position.Z) == -side));
            Assert.IsTrue(All(e, "shop").Concat(All(e, "house")).All(o => o.Bounds.Min.X > road.Bounds.Min.X - 3 && o.Bounds.Max.X < road.Bounds.Max.X + 3 && Clear(e, o)));
        }

        [TestCase("zoom in", "in")] [TestCase("show me the city from above", "above")] [TestCase("bird's eye view", "above")] [TestCase("show me everything", "all")] [TestCase("look from the left", "left")] [TestCase("focus on the red car", "at")] [TestCase("show me house 1", "at")]
        public void TheCameraListensToo(string said, string view)
        {
            var e = Talk("add a red car", "add a house"); int steps = e.State.Objects.Count; var r = e.Execute(said); Assert.IsTrue(r.Ok, r.Message); Assert.AreEqual(Op.View, r.Commands[0].Op); Assert.AreEqual(view, r.Commands[0].Name); Assert.AreEqual(view == "at" ? 1 : 0, e.LookAt.Count);
            Assert.AreEqual(steps, e.State.Objects.Count); Assert.IsTrue(e.Execute("undo").Ok); Assert.AreEqual(1, e.State.Objects.Count, "looking is not a step to undo");
        }

        [Test] public void AnEmptyWorldGetsItsWoodsFirst() { var e = Talk("add a cabin in the woods"); Assert.Greater(All(e, "tree").Count, 5); Assert.AreEqual(1, All(e, "house").Count); }

        [Test] public void CarsOnAStreetFaceEachOtherAlongIt()
        {
            var e = Talk("add a long road", "add a police car on the road", "add a fire truck on the road", "make the police car face the fire truck"); var a = The(e, "police car"); var b = The(e, "fire truck"); var nose = new Vec3(0, 0, -1).Rotated(a.Yaw);
            Assert.Greater(nose.X * (b.Position.X - a.Position.X), 0); Assert.Less(Math.Abs(nose.Z), 0.01f);
        }

        [Test] public void SeveralAreMeantByThem() { var e = Talk("add a street and put houses on both sides and make them all white"); Assert.IsTrue(All(e, "house").All(h => h.Color == "white")); Assert.AreNotEqual("white", The(e, "street").Color); }

        [Test] public void CornersOfAJunctionATableAndTheRoom()
        {
            var e = Talk("add a road", "add another road crossing it", "add 4 tall buildings, one on each corner", "put traffic lights at the intersection");
            foreach (var type in new[] { "building", "traffic light" }) { var l = All(e, type); Assert.AreEqual(4, l.Count); Assert.AreEqual(4, l.Select(o => (Math.Sign(o.Position.X), Math.Sign(o.Position.Z))).Distinct().Count()); Assert.IsTrue(l.All(o => Clear(e, o))); }
            e = Talk("add a table", "put a cup on each corner of the table"); var t = The(e, "table"); Assert.AreEqual(4, All(e, "cup").Count(c => c.SupportId == t.Id && Math.Abs(c.Position.X - t.Position.X) > 0.4f && Math.Abs(c.Position.Z - t.Position.Z) > 0.2f));
        }

        [Test] public void EveryHouseGetsItsOwnFence()
        {
            var e = Talk("add 3 houses in a row", "add a fence around each house"); var f = All(e, "fence"); Assert.AreEqual(12, f.Count);
            foreach (var h in All(e, "house")) Assert.AreEqual(4, f.Count(p => p.RefIds.Contains(h.Id)));
            e = Talk("add 3 houses in a row", "add a fence around the houses"); Assert.AreEqual(4, All(e, "fence").Count);
        }

        [Test] public void AFenceFollowsItsHouse()
        {
            var e = Talk("add a house", "add a fence around the house", "make the house much bigger"); var h = The(e, "house"); Ring();
            Assert.IsTrue(e.Execute("move the house 5 metres to the left").Ok); h = The(e, "house"); Ring();
            Assert.IsTrue(e.Execute("rotate the house 90 degrees").Ok); h = The(e, "house"); Ring();
            void Ring()
            {
                var f = All(e, "fence"); Assert.AreEqual(4, f.Count); Assert.AreEqual(h.Position.X, f.Average(p => p.Position.X), 0.05f); Assert.AreEqual(h.Position.Z, f.Average(p => p.Position.Z), 0.05f);
                Assert.Less(f.Min(p => p.Position.X), h.Bounds.Min.X); Assert.Greater(f.Max(p => p.Position.X), h.Bounds.Max.X); Assert.Less(f.Min(p => p.Position.Z), h.Bounds.Min.Z); Assert.Greater(f.Max(p => p.Position.Z), h.Bounds.Max.Z); Sound(e, "ring");
            }
        }

        [Test] public void MoreAnimalsThanThePenHolds()
        {
            var e = Talk("build me a farm", "add five more cows inside the fence"); var f = All(e, "fence"); var cows = All(e, "cow"); Assert.AreEqual(8, cows.Count);
            Assert.IsTrue(cows.All(c => c.Position.X > f.Min(p => p.Position.X) && c.Position.X < f.Max(p => p.Position.X) && c.Position.Z > f.Min(p => p.Position.Z) && c.Position.Z < f.Max(p => p.Position.Z)));
        }

        [Test] public void BoatsMakeWayForABridge()
        {
            var e = Talk("make a big lake", "put 3 sailboats on it", "add a bridge over the lake", "add two people on the bridge"); var lake = The(e, "lake"); var b = The(e, "bridge");
            Assert.IsTrue(All(e, "sailboat").All(o => o.SupportId == lake.Id)); Assert.LessOrEqual(b.Bounds.Min.Z, lake.Bounds.Min.Z); Assert.GreaterOrEqual(b.Bounds.Max.Z, lake.Bounds.Max.Z); Assert.IsTrue(All(e, "person").All(p => p.SupportId == b.Id));
        }

        [Test] public void WithoutLeavingAnythingOut()
        {
            var e = Talk("add a long road with 2 houses on each side, each with a walkway and a car in the driveway"); Assert.AreEqual(4, All(e, "house").Count); Assert.AreEqual(4, All(e, "walkway").Count); Assert.AreEqual(4, All(e, "car").Count);
            e = Talk("add a long main road", "add a house on each side of the road with a walkway up to each house", "now add a bench beside each walkway and a tree behind each bench");
            Assert.AreEqual(2, All(e, "bench").Count); Assert.AreEqual(2, All(e, "tree").Count); Assert.IsTrue(All(e, "bench").Concat(All(e, "tree")).All(o => Clear(e, o)));
        }

        [Test] public void WhatWasMeantByIt()
        {
            var e = Talk("put a desk against the wall with a chair in front of it and a laptop on top of it"); Assert.AreEqual(The(e, "desk").Id, The(e, "laptop").SupportId);
            e = Talk("add a table", "actually make it two tables", "make the left one red and the right one blue"); var t = All(e, "table").OrderBy(o => o.Position.X).ToList(); Assert.AreEqual("red", t[0].Color); Assert.AreEqual("blue", t[1].Color);
            e = Talk("ummm can u like add a uh big red car", "and another one but blue", "put em next to each other", "now flip the red one lol", "ok flip it back", "put a cat on the blue car"); Assert.AreEqual(All(e, "car").First(c => c.Color == "blue").Id, The(e, "cat").SupportId);
            e = Talk("add 3 houses in a row", "make the middle house red"); Assert.AreEqual("red", All(e, "house").OrderBy(o => o.Position.X).ElementAt(1).Color);
            e = Talk("add a car", "thats too big"); Assert.Less(The(e, "car").Scale, 1);
            e = Talk("add 3 chairs", "i don't like the chairs, remove them"); Assert.AreEqual(0, All(e, "chair").Count); Assert.IsTrue(e.Execute("bring them back").Ok); Assert.AreEqual(3, All(e, "chair").Count);
        }

        [Test] public void EveryoneGathersRound()
        {
            var e = Talk("create a cozy winter village at night with snow", "add a christmas tree in the center", "gather everyone around the christmas tree"); var t = The(e, "christmas tree"); var p = All(e, "person");
            Assert.GreaterOrEqual(p.Count, 3); Assert.IsTrue(p.All(o => Vec3.FlatDistance(o.Position, t.Position) < 4)); Assert.IsTrue(p.Any(o => o.Position.X < t.Position.X) && p.Any(o => o.Position.X > t.Position.X));
        }

        [Test] public void GroupsAndDifferentSizes()
        {
            var e = Talk("add some animals", "add a car", "delete the animals"); Assert.AreEqual(1, e.State.Objects.Count);
            e = Talk("add 4 buildings", "make them different heights"); Assert.GreaterOrEqual(All(e, "building").Select(o => o.Floors).Distinct().Count(), 3);
        }

        [TestCase("shirt")] [TestCase("monkey")] [TestCase("frog")] [TestCase("king")] [TestCase("glove")] [TestCase("bank")] 
        public void RealWordsAreNotTypingMistakes(string word)
        {
            var r = new SceneEngine().Execute("add a " + word); Assert.IsFalse(r.Ok); Assert.AreEqual(ErrorKind.UnknownObject, r.Error); StringAssert.Contains(word, r.Message); StringAssert.Contains("I can add", r.Message);
        }

        [TestCase("add a chiar", "chair")] [TestCase("add a hosue", "house")] [TestCase("add a tabel", "table")] [TestCase("add a tractr", "tractor")]
        public void TypingMistakesStillAre(string said, string type) => The(Talk(said), type);

        [Test] public void EverythingOfferedInsteadExists()
        {
            foreach (var word in new[] { "lion", "shark", "wizard", "excavator", "shirt", "hammer", "fork", "banana", "curtain", "phone", "pencil", "violin", "racket", "theater", "chimney" })
            {
                var said = Kin.Offer(word); Assert.IsNotNull(said, word);
                foreach (var part in said.Substring(said.IndexOf("I can add ") + 10).TrimEnd('.').Replace(" or ", ", ").Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries)) Assert.IsTrue(new SceneEngine().Execute("add " + part).Ok, word + ": " + part);
            }
        }

        [Test] public void TheReasonNamesTheThing()
        {
            var e = Talk("add a table", "add a chair", "the table is too small, make it bigger"); Assert.Greater(The(e, "table").Scale, 1); Assert.AreEqual(1, The(e, "chair").Scale, 1e-3);
            e = Talk("add a lamp and a sofa", "the lamp looks weird, delete it"); Assert.AreEqual(0, All(e, "lamp").Count); The(e, "sofa");
        }

        [Test] public void AStackComesDownOntoTheTable()
        {
            var e = Talk("add a table", "add a stack of three cubes on the table", "delete cube 1"); var table = The(e, "table"); var cubes = All(e, "cube").OrderBy(o => o.Position.Y).ToList();
            Assert.AreEqual(table.Id, cubes[0].SupportId); Assert.AreEqual(cubes[0].Id, cubes[1].SupportId); Assert.AreEqual(table.SurfaceY, cubes[0].Position.Y, 0.01f); Assert.AreEqual(cubes[0].SurfaceY, cubes[1].Position.Y, 0.01f);
            Assert.IsTrue(e.Execute("remove everything from the table").Ok); Assert.AreEqual(1, e.State.Objects.Count, "the table stays, the whole stack goes");
        }

        [Test] public void PolitePhrasesAndDetailsDoNotGetInTheWay()
        {
            var e = Talk("add a table", "add a lamp on the table", "add a sofa behind the table", "add a blue chair to the left of the table");
            Assert.IsTrue(e.Execute("oh dear, could someone make the lamp on the table bigger?").Ok); Assert.Greater(The(e, "lamp").Scale, 1f);
            Assert.IsTrue(e.Execute("turn the blue chair around to look at the sofa").Ok); var c = The(e, "chair"); var to = The(e, "sofa").Position - c.Position; var nose = new Vec3(0, 0, -1).Rotated(c.Yaw); Assert.AreEqual(1, (nose.X * to.X + nose.Z * to.Z) / Vec3.FlatDistance(The(e, "sofa").Position, c.Position), 0.02f);
            var t = The(e, "table").Position; var f = The(e, "sofa").Position; Assert.IsTrue(e.Execute("i need the table and the sofa to switch places").Ok); Assert.Less(Vec3.FlatDistance(The(e, "table").Position, f), 1f); Assert.Less(Vec3.FlatDistance(The(e, "sofa").Position, t), 1f);
            Assert.IsTrue(e.Execute("replace the lamp on the table with a vase").Ok); Assert.AreEqual(0, All(e, "lamp").Count); Assert.AreEqual(The(e, "table").Id, The(e, "vase").SupportId);
        }

        [Test] public void ReasonsAndRoundaboutPhrasesAreUnderstood()
        {
            var e = Talk("add a table", "add a lamp on the table", "add a blue chair to the left of the table", "add a sofa to the right of the table");
            Assert.IsTrue(e.Execute("make the lamp bigger for this shot").Ok); Assert.Greater(The(e, "lamp").Scale, 1f);
            Assert.IsTrue(e.Execute("i want a vase instead of the lamp").Ok); Assert.AreEqual(0, All(e, "lamp").Count); Assert.AreEqual(The(e, "table").Id, The(e, "vase").SupportId);
            float yaw = The(e, "chair").Yaw; e.Execute("rotate the chair 90 degrees"); Assert.IsTrue(e.Execute("rotate the chair left until it faces the table").Ok); Assert.AreEqual(0, Math.Sin((The(e, "chair").Yaw - yaw) * Math.PI / 180), 0.05);
            Assert.IsTrue(e.Execute("i need a duplicate of that blue chair").Ok); Assert.AreEqual(2, All(e, "chair").Count); Assert.IsTrue(e.Execute("cut out the vase").Ok); Assert.AreEqual(0, All(e, "vase").Count);
            e = Talk("create a stack consisting of exactly three cubes"); Assert.AreEqual(2, All(e, "cube").Count(o => o.SupportId != 0));
            e = Talk("add a table", "place four chairs so that they face the table"); Assert.AreEqual(4, All(e, "chair").Count);
        }

        [Test] public void NearbyPhrasesKeepTheirOwnMeaning()
        {
            var e = Talk("add a table", "add a lamp on the table", "add a chair in front of the table"); e.Execute("move the chair to the side"); Assert.AreEqual(Pose.Upright, The(e, "chair").Pose);
            Assert.IsTrue(e.Execute("take everything off the table").Ok); Assert.AreEqual(1, All(e, "table").Count); Assert.AreEqual(1, All(e, "chair").Count); Assert.AreEqual(0, All(e, "lamp").Count);
            e = Talk("add a house"); var r = e.Execute("add a rug, a sofa and curtains"); Assert.IsTrue(r.Ok); Assert.AreEqual(1, All(e, "sofa").Count); Assert.IsTrue(r.Notes.Any(n => n.Contains("curtains")), "what was left out is said");
        }

        [Test] public void WhatCannotBeDoneIsLeftOutAndSaid()
        {
            var e = new SceneEngine(); var r = e.Execute("add a house with a red roof"); Assert.IsTrue(r.Ok, r.Message); The(e, "house"); Assert.IsTrue(r.Notes.Any(n => n.Contains("red roof")));
            e = new SceneEngine(); r = e.Execute("add a chair, a unicorn and a lamp"); Assert.IsTrue(r.Ok, r.Message); Assert.AreEqual(2, e.State.Objects.Count); Assert.IsTrue(r.Notes.Any(n => n.Contains("unicorn")));
            foreach (var no in new[] { "add a unicorn", "put a lamp on the unicorn" }) { e = new SceneEngine(); Assert.IsFalse(e.Execute(no).Ok, no); Assert.AreEqual(0, e.State.Objects.Count); }
        }

        [Test] public void ACastleWithWallsAGateAndTowers()
        {
            var e = Talk("add a castle on a hill", "surround the castle with a wall", "put a gate in the front wall", "add a tower at each corner of the wall"); var c = The(e, "castle"); var g = The(e, "gate"); Assert.Less(g.Position.Z, c.Position.Z);
            var t = All(e, "building"); Assert.AreEqual(4, t.Count); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Assert.AreEqual(1, t.Count(o => Math.Sign(o.Position.X - c.Position.X) == x && Math.Sign(o.Position.Z - c.Position.Z) == z));
        }

        [Test] public void ScenesAndRowsGoWhereTheyWereAsked()
        {
            var e = Talk("add a house", "build a park behind the house"); var h = The(e, "house"); Assert.IsTrue(e.State.Objects.Where(o => o != h).All(o => o.Position.Z > h.Position.Z));
            e = Talk("add a house", "add a pond behind the house", "plant a row of trees behind the house"); h = The(e, "house"); var t = All(e, "tree"); Assert.AreEqual(5, t.Count); Assert.IsTrue(t.All(o => o.Position.Z > h.Position.Z + 3));
        }

        // ---- doors and facing ----

        static Vec3 Front(SceneObject o) => new Vec3(0, 0, -1).Rotated(o.Yaw);
        /// <summary>1 when the front of something points straight at a road beside it, -1 when it points straight away from the only one.</summary>
        static float ToRoad(SceneEngine e, SceneObject o)
        {
            float how = -2;
            foreach (var r in All(e, "street"))
            {
                var q = (o.Position - r.Position).Rotated(-r.Yaw); q.X = Math.Max(-r.Size.X / 2, Math.Min(r.Size.X / 2, q.X)); q.Z = Math.Max(-r.Size.Z / 2, Math.Min(r.Size.Z / 2, q.Z)); q.Y = 0;
                var d = q.Rotated(r.Yaw) + r.Position - o.Position; float l = (float)Math.Sqrt(d.X * d.X + d.Z * d.Z); if (l < 14 && l > 0.01f) how = Math.Max(how, (Front(o).X * d.X + Front(o).Z * d.Z) / l);
            }
            return how;
        }
        static Vec3 DoorOf(SceneObject h) => h.Position + Front(h) * (h.Size.Z / 2);
        static bool PathToDoor(SceneEngine e, SceneObject h) => e.State.Objects.Any(p => p.Def.Path && new[] { -1, 1 }.Any(x => Vec3.FlatDistance(p.Position + new Vec3(x * p.Size.X / 2, 0, 0).Rotated(p.Yaw), DoorOf(h)) < 0.9f));

        /// <summary>Three sentences spoken by a real user, word for word.</summary>
        [Test] public void AUsersCityIsOrganizedWithItsDoorsToTheRoad()
        {
            var e = Talk("Create a city with multiple buildings and roads and traffic lights and maybe even street lights"); int all = e.State.Objects.Count; var b = All(e, "building"); Assert.GreaterOrEqual(b.Count, 4);
            Assert.IsTrue(b.All(h => ToRoad(e, h) > 0.99f), "doors to the road"); Assert.IsTrue(b.All(h => Clear(e, h))); Assert.GreaterOrEqual(All(e, "streetlight").Count, 4); Assert.GreaterOrEqual(All(e, "traffic light").Count, 2);
            Assert.IsTrue(e.Execute("organize the city more and make the buildings walkways and make the building doors face the street").Ok); Sound(e, "organize"); b = All(e, "building");
            Assert.IsTrue(b.All(h => ToRoad(e, h) > 0.99f)); Assert.IsTrue(b.All(h => PathToDoor(e, h)), "a walkway to every door"); Assert.AreEqual(all, e.State.Objects.Count, "nothing is lost or added");
            float before = All(e, "street").Sum(r => r.Size.X); var said = e.Execute("make the road longer and make the buildings on both sides of the street not in front of the road and make the buildings face the road like the door of the building face the road"); Assert.IsTrue(said.Ok, said.Message); Sound(e, "longer");
            b = All(e, "building"); Assert.Greater(All(e, "street").Sum(r => r.Size.X), before + 5); Assert.IsTrue(b.All(h => ToRoad(e, h) > 0.99f)); Assert.IsTrue(b.All(h => Clear(e, h)), "none stands on the road"); Assert.IsTrue(b.Any(h => Front(h).Z > 0.9f) && b.Any(h => Front(h).Z < -0.9f), "both sides");
        }

        [TestCase("make the houses face the road")] [TestCase("make the house doors face the street")] [TestCase("turn the houses so their doors face the road")] [TestCase("the houses are facing the wrong way")] [TestCase("rotate the houses so that the entrances point to the road")] [TestCase("i want every house to face the road")]
        public void HousesFaceTheRoadSquarely(string said)
        {
            var e = Talk("add a road", "make the road 40 meters long", "add 3 houses behind the road", "rotate the houses 180 degrees", said); Assert.IsTrue(All(e, "house").All(h => Math.Abs(ToRoad(e, h) - 1) < 0.001f), "not askew towards its middle"); Assert.AreEqual(0, All(e, "door").Count);
        }

        [Test] public void ARoadAtAnAngleIsFacedToo()
        {
            var e = Talk("add a road", "rotate the road 30 degrees", "add 4 houses along the road", "make the houses face away from the road"); Assert.IsTrue(All(e, "house").All(h => ToRoad(e, h) < -0.99f));
            Assert.IsTrue(e.Execute("make the houses face the road").Ok); Assert.IsTrue(All(e, "house").All(h => ToRoad(e, h) > 0.99f));
            foreach (var how in new[] { "with its door facing the road", "with its door towards the road", "facing the road" }) { e = Talk("add a road", "add a house in front of the road " + how); Assert.Greater(ToRoad(e, The(e, "house")), 0.99f, how); }
        }

        [Test] public void TheDoorIsAPlace()
        {
            var e = Talk("add a house", "rotate the house 90 degrees", "add a person at the door of the house", "put a bush on each side of the door"); var h = The(e, "house"); var p = The(e, "person"); Assert.Less(Vec3.FlatDistance(p.Position, DoorOf(h)), 1.5f);
            var side = new Vec3(1, 0, 0).Rotated(h.Yaw); float Across(SceneObject o) { var d = o.Position - h.Position; return d.X * side.X + d.Z * side.Z; }
            var b = All(e, "bush"); Assert.AreEqual(2, b.Count); Assert.Less(Across(b[0]) * Across(b[1]), 0, "one on each side"); Assert.IsTrue(b.All(o => Math.Abs(Across(o)) - o.Size.X / 2 > 0.6f), "the way in stays free"); Assert.IsTrue(b.All(o => Vec3.FlatDistance(o.Position, DoorOf(h)) < 3));
        }

        [Test] public void ASeparateDoorIsStillADoor()
        {
            var e = Talk("add a door", "make the door bigger", "put a plant next to the door"); Assert.Greater(The(e, "door").Scale, 1.1f); Assert.AreEqual(1, All(e, "plant").Count);
        }

        [Test] public void AWalkwayEndsAtTheDoor()
        {
            var e = Talk("add a road", "add a house 6 meters behind the road", "rotate the house 180 degrees", "add a walkway from the road to the house"); var h = The(e, "house"); Assert.IsTrue(PathToDoor(e, h)); Assert.Greater(ToRoad(e, h), 0.99f);
            e = Talk("add a house", "put a driveway in front of the house"); Assert.IsTrue(PathToDoor(e, The(e, "house")));
        }

        [TestCase("where is the door", "front")] [TestCase("which way is the house facing", "front")] [TestCase("where is the door of the house", "front")]
        public void ItKnowsWhereTheDoorIs(string ask, string way)
        {
            var e = Talk("add a house"); StringAssert.Contains(way, e.Execute(ask).Message); Assert.IsTrue(e.Execute("make the door face left").Ok); StringAssert.Contains("left", e.Execute(ask).Message);
            e = Talk("add a road", "add a house behind the road"); StringAssert.Contains("street 1", e.Execute(ask).Message);
        }

        [Test] public void SeatsAndScreensLookAtEachOther()
        {
            var e = Talk("add a sofa", "add a tv in front of the sofa"); Assert.Greater(Front(The(e, "tv")).Z, 0.99f); Assert.Less(Front(The(e, "sofa")).Z, -0.99f);
            e = Talk("add a fireplace", "put two armchairs in front of the fireplace"); Assert.IsTrue(All(e, "armchair").All(o => Front(o).Z > 0.99f));
            e = Talk("add a whiteboard", "add 6 desks in 2 rows in front of the whiteboard", "add a chair behind each desk"); var c = All(e, "chair"); Assert.AreEqual(6, c.Count); Assert.IsTrue(c.All(o => Front(o).Z > 0.99f), "the class looks at the board"); Assert.IsTrue(c.All(o => o.Position.Z < The(e, "whiteboard").Position.Z));
            e = Talk("add a pond", "add a bench next to the pond"); var b = The(e, "bench"); var d = The(e, "pond").Position - b.Position; Assert.Greater(Front(b).X * d.X + Front(b).Z * d.Z, 0);
            e = Talk("add two people talking to each other"); var two = All(e, "person"); Assert.Less(Front(two[0]).Z * Front(two[1]).Z, -0.99f);
        }

        [Test] public void AVillageIsTidiedAlongItsRoad()
        {
            var e = Talk("add a road", "add 6 houses", "rotate house 2 40 degrees", "add a car in front of house 1", "organize the houses"); var h = All(e, "house"); Assert.AreEqual(6, h.Count); Assert.IsTrue(h.All(o => ToRoad(e, o) > 0.99f && Clear(e, o))); Assert.AreEqual(1, All(e, "car").Count);
            Assert.AreEqual(3, h.Count(o => o.Position.Z > The(e, "street").Position.Z)); Assert.IsTrue(e.Execute("undo").Ok);
        }

        /// <summary>"It" is the road the sentence is about, not the car that was mentioned before.</summary>
        [TestCase("align all four houses along the road with their doors facing it", 1)] [TestCase("make sure the houses don't face the road", -1)] [TestCase("point the doors of houses 1 through 4 away from the road", -1)] [TestCase("rotate the houses to make sure their doors point away from the road", -1)] [TestCase("the doors should be on the street side", 1)]
        public void TheRoadIsMeant(string said, int way)
        {
            var e = Talk("add a road", "make the road 40 meters long", "add 4 houses along the road", "rotate house 1 40 degrees", "rotate house 2 100 degrees", "add a car to the right of the road"); var r = e.Execute(said); Assert.IsTrue(r.Ok, r.Message); Assert.IsTrue(All(e, "house").All(h => ToRoad(e, h) * way > 0.99f), r.Message);
        }

        [Test] public void QuestionsAboutFacingChangeNothing()
        {
            var e = Talk("add a road", "add 2 houses behind the road", "rotate house 2 180 degrees"); string Now() => string.Join(" ", e.State.Objects.Select(o => o.Name + o.Position.X + " " + o.Position.Z + " " + o.Yaw)); var was = Now();
            foreach (var ask in new[] { "which houses are facing the road", "is house 1 facing the road", "which way is house 2 facing" }) { var r = e.Execute(ask); Assert.IsTrue(r.Ok, r.Message); StringAssert.Contains("faces", r.Message); Assert.AreEqual(was, Now(), ask); }
            e.Execute("turn every house to the left"); Assert.IsTrue(e.Execute("now put them back").Ok); Assert.AreEqual(was, Now());
        }

        // ---- objects by number ----

        [TestCase("rotate houses 1, 2 and 3 so they face the road", "1 2 3")] [TestCase("rotate house 1 through house 3 so all front doors face the road", "1 2 3")] [TestCase("make houses two and three face the street", "2 3")] [TestCase("make house number three face the road", "3")]
        [TestCase("align house one's entrance to face directly toward the road", "1")] [TestCase("rotate house 2 until its front door points straight at the road", "2")] [TestCase("turn house one around so the door looks at the road", "1")] [TestCase("make houses 1 to 2 parallel to the road", "1 2")]
        public void NumberedHousesAreTurned(string said, string which)
        {
            var e = Talk("add a road", "make the road 40 meters long", "add 4 houses behind the road", "rotate house 1 100 degrees", "rotate house 2 130 degrees", "rotate house 3 160 degrees", "rotate house 4 190 degrees"); var was = All(e, "house").ToDictionary(h => h.Number, h => h.Yaw);
            var r = e.Execute(said); Assert.IsTrue(r.Ok, r.Message); foreach (var h in All(e, "house")) if (which.Contains(h.Number.ToString())) Assert.Greater(ToRoad(e, h), 0.99f, h.Name); else Assert.AreEqual(was[h.Number], h.Yaw, 0.01f, h.Name + " was not mentioned");
        }

        [Test] public void NumbersThatCountSomethingElse()
        {
            var e = Talk("add a car", "move car 1 2 meters left"); Assert.AreEqual(-2, The(e, "car").Position.X, 0.01f); Assert.AreEqual("add a house and 2 cars", Everyday.Numbered("add a house and 2 cars")); Assert.AreEqual("move house 1 and 2 cars", Everyday.Numbered("move house 1 and 2 cars")); Assert.AreEqual("move house 1 to house 4", Everyday.Numbered("move house 1 to house 4"));
            Assert.AreEqual("paint house 2 and house 3 red", Everyday.Numbered("paint houses 2 and 3 red")); Assert.AreEqual("move the chair one meter left", Everyday.Numbered("move the chair one meter left"));
        }

        /// <summary>"Out" used to be read as "out of the scene", so this deleted the house.</summary>
        [TestCase("make house 1 face out")] [TestCase("make the front door of house 1 face outside")] [TestCase("make house 1 face outwards")] [TestCase("make it point out")] [TestCase("hey man, turn it around")] [TestCase("make it stand out")]
        public void NothingIsLostByTurningIt(string said) { var e = Talk("add a house"); e.Execute(said); Assert.AreEqual("house", string.Join(",", e.State.Objects.Select(o => o.Type))); }

        [TestCase("add two bushes flanking the entrance of the house", 2)] [TestCase("add two bushes on both sides of the door", 2)] [TestCase("add two bushes on each side of the door", 4)] [TestCase("put a bush next to the front door on both sides", 2)] public void BushesAtTheDoor(string said, int n) => Assert.AreEqual(n, All(Talk("add a house", said), "bush").Count);

        [Test] public void TwoSidesTwoGroups()
        {
            var e = Talk("add a road", "make the road 40 meters long", "add 4 houses behind the road", "put houses 2 and 3 on one side and houses 1 and 4 on the other side"); var h = All(e, "house"); float z = The(e, "street").Position.Z; bool Far(int n) => h.First(o => o.Number == n).Position.Z > z;
            Assert.IsTrue(Far(2) == Far(3) && Far(1) == Far(4) && Far(1) != Far(2)); Assert.IsTrue(h.All(o => ToRoad(e, o) > 0.99f));
        }

        [Test] public void TossedIsNotAlwaysThrownAway() { var e = Talk("add a table", "put a lamp on the table", "toss the lamp onto its side"); Assert.AreNotEqual(Pose.Upright, The(e, "lamp").Pose); Assert.IsTrue(e.Execute("toss the lamp").Ok); Assert.AreEqual(0, All(e, "lamp").Count); }

        [TestCase("swing house 2 round", "rotate the house 180 degrees", "rotate house 2 180 degrees")] [TestCase("spin houses one and three", "rotate the beige house; rotate the beige house", "rotate house 1 and house 3")] [TestCase("spin the house", "rotate the house", "rotate the house")]
        [TestCase("put someone by house two", "add a person next to the house", "add a person next to house 2")] [TestCase("point house 1 at house 2", "make house 1 face house 2", "make house 1 face house 2")]
        public void AModelsAnswerGetsItsNumbersBack(string said, string answer, string fixedAnswer) => Assert.AreEqual(fixedAnswer, Everyday.Renumber(said, answer));

        [TestCase("organize the city more and make the buildings nicer", "city", "build a park; make the buildings bigger", "make the buildings bigger")] [TestCase("organize this place", "city", "build a park scene", null)] [TestCase("tidy things up", "city", "delete everything", null)]
        [TestCase("i want somewhere for kids to play", "a house", "build a playground", "build a playground")] [TestCase("get rid of all of it", "a house", "delete everything", "delete everything")] [TestCase("kids area", "", "build a playground", "build a playground")]
        public void AModelCantReplaceTheSceneUnasked(string said, string scene, string answer, string kept) => Assert.AreEqual(kept, RewriteGuard.Check(said, scene, answer));

        [TestCase("hello")] [TestCase("thanks")]
        public void SmallTalkChangesNothing(string said) => Assert.AreEqual(0, Talk(said).State.Objects.Count);
    }
}
