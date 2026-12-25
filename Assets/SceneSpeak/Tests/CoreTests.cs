using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SceneSpeak.Core;

namespace SceneSpeak.Tests
{
    public class CoreTests
    {
        static SceneEngine Run(params string[] commands)
        {
            var e = new SceneEngine { Store = new MemoryStore() };
            foreach (var c in commands) { var r = e.Execute(c); Assert.IsTrue(r.Ok, $"\"{c}\" failed: {r.Error} {r.Message}"); Sane(e, c); }
            return e;
        }

        [Test]
        public void SeatsFaceTheFireAndRugsGoUnderFurniture()
        {
            var e = Run("add a fireplace", "add an armchair in front of it", "add a rug under the armchair", "add a tv and a sofa in front of it");
            SceneObject F(string t) => e.State.Objects.First(o => o.Type == t); var chair = F("armchair"); var fire = F("fireplace");
            // Fronts are at -Z, so a chair turned half way round looks at the fire behind it.
            Assert.AreEqual(0, Math.Abs(Math.IEEERemainder(chair.Yaw - 180, 360)), 1); Assert.Less(chair.Position.Z, fire.Position.Z); Assert.AreEqual(0, Math.Abs(Math.IEEERemainder(F("sofa").Yaw - 180, 360)), 1);
            Assert.Less(Vec3.FlatDistance(F("rug").Position, chair.Position), .5f); Assert.IsFalse(new SceneEngine().Execute("add a rug under the pond").Ok);
            var two = Run("add a table", "add a bookshelf", "add an armchair and put a rug under it"); Assert.Less(Vec3.FlatDistance(two.State.Objects.First(o => o.Type == "rug").Position, two.State.Objects.First(o => o.Type == "armchair").Position), .5f);
        }

        static void Sane(SceneEngine e, string after)
        {
            Assert.AreEqual(0, RelationChecker.CountOverlaps(e.State), "overlap after " + after);
            foreach (var o in e.State.Objects)
            {
                Assert.IsTrue(RelationChecker.Supported(e.State, o), $"{o.Name} unsupported after {after}");
                Assert.IsTrue(RelationChecker.InRoom(o), $"{o.Name} outside after {after}");
                Assert.IsTrue(RelationChecker.Holds(e.State, o), $"{o.Name} {o.Relation} broken after {after}");
            }
        }

        static void Fails(SceneEngine e, string c, ErrorKind kind)
        {
            var before = e.State; var r = e.Execute(c);
            Assert.AreEqual(kind, r.Error, $"\"{c}\": {r.Message}");
            Assert.AreSame(before, e.State, "scene must be unchanged");
            Assert.IsNotEmpty(r.Message);
        }

        static SceneObject Get(SceneEngine e, string type, int n = 1) => e.State.Objects.Single(o => o.Type == type && o.Number == n);

        // ---- walking inside the world ----

        [Test] public void WalkingStopsAtWallsAndSlidesAlongThem()
        {
            var e = Run("add a house"); var f = new Footing(e.State); var (at, yaw) = f.InFrontOf(Get(e, "house")); Assert.IsFalse(f.Blocked(at));
            var ahead = new Vec3(0, 0, 1).Rotated(yaw); var p = at; for (int i = 0; i < 400; i++) p = f.Move(p, ahead * 0.05f);
            Assert.IsFalse(f.Blocked(p)); Assert.Greater(Math.Abs(p.Z), 2.5f, "walked into the house");
            var wall = p; for (int i = 0; i < 100; i++) p = f.Move(p, ahead.Rotated(60) * 0.05f); Assert.Greater(Vec3.FlatDistance(p, wall), 2, "stuck on the wall");
        }

        [Test] public void WalkingCrossesABridgeAndClimbsStairs()
        {
            var e = Run("add a bridge"); var b = Get(e, "bridge"); var f = new Footing(e.State); var p = b.Position + new Vec3(0, 0, -5).Rotated(b.Yaw); var to = new Vec3(0, 0, 0.06f).Rotated(b.Yaw); float high = 0;
            for (int i = 0; i < 170; i++) { p = f.Move(p, to); p.Y = f.Ground(p); high = Math.Max(high, p.Y); }
            Assert.Greater(high, 0.8f); Assert.Less(p.Y, 0.05f); Assert.Greater((p - b.Position).Rotated(-b.Yaw).Z, 4);
            e = Run("add stairs"); var s = Get(e, "stairs"); f = new Footing(e.State); p = s.Position + new Vec3(0, 0, -2).Rotated(s.Yaw); to = new Vec3(0, 0, 0.05f).Rotated(s.Yaw);
            for (int i = 0; i < 60; i++) { p = f.Move(p, to); p.Y = f.Ground(p); } Assert.Greater(p.Y, 1.5f);
        }

        [Test] public void EveryObjectCanBeWalkedUpTo()
        {
            foreach (var id in Catalog.Types.Keys)
            {
                var e = Run("add a " + id); var o = e.State.Objects[0]; var r = e.Execute("walk to the " + id); Assert.IsTrue(r.Ok, id + ": " + r.Message); Assert.AreEqual(o.Id, e.WalkTo, id);
                var f = new Footing(e.State); var (at, yaw) = f.InFrontOf(o); Assert.IsFalse(f.Blocked(at), id); Assert.Less(at.Y, 0.3f, id);
                Assert.Less(Vec3.FlatDistance(at, o.Position), 16 + Math.Max(o.Size.X, o.Size.Z) / 2, id); Assert.Greater(Vec3.FlatDistance(f.Move(at, new Vec3(0, 0, -1).Rotated(yaw)), at), 0.6f, id + " is a trap");
            }
        }

        [Test] public void EveryReadySceneCanBeEntered()
        {
            foreach (var x in Recipes.Steps.Keys)
            {
                var e = Run(); Assert.IsTrue(e.Execute("build a " + x).Ok, x); var f = new Footing(e.State); var (at, yaw) = Footing.Entrance(e.State, f, 24); Assert.IsFalse(f.Blocked(at), x);
                // Wander about at random and never end up inside anything.
                var rnd = new Random(3); float turn = yaw, path = 0; for (int i = 0; i < 1500; i++) { if (i % 50 == 0) turn += rnd.Next(-120, 120); var to = f.Move(at, new Vec3(0, 0, 0.12f).Rotated(turn)); path += Vec3.FlatDistance(to, at); at = to; at.Y = f.Ground(at); Assert.IsFalse(f.Blocked(at), x); }
                Assert.Greater(path, 40, x + ": hardly any room to walk");
            }
        }

        [Test] public void ThingsAppearInFrontOfSomeoneWalking()
        {
            var e = Run("add a road"); e.Viewer = (new Vec3(-10, 0, 8), 90); Assert.IsTrue(e.Execute("add a bench in front of me").Ok); var b = Get(e, "bench"); Assert.Greater(b.Position.X, -9); Assert.Less(b.Position.X, -3); Assert.AreEqual(8, b.Position.Z, 1.5f);
            Assert.IsFalse(new Footing(e.State).Blocked(e.Viewer.Value.Position), "built on top of the walker");
        }

        class MemoryStore : ISceneStore
        {
            readonly Dictionary<string, SceneState> d = new Dictionary<string, SceneState>();
            public void Save(string n, SceneState s) => d[n] = s;
            public SceneState Load(string n) => d.TryGetValue(n, out var s) ? s.Clone() : null;
        }

        [TestCase("add a red chair", 1, "chair", "red")]
        [TestCase("Could you please create two large blue boxes?", 2, "cube", "blue")]
        [TestCase("a couple of green trees", 2, "tree", "green")]
        [TestCase("I want a sofa.", 1, "sofa", "gray")]
        [TestCase("make a light blue vase", 1, "vase", "light blue")]
        [TestCase("add a tabel", 1, "table", "brown")]
        [TestCase("add to chairs", 2, "chair", "brown")]
        [TestCase("there is a wooden bench", 1, "bench", "brown")]
        public void Adds(string text, int count, string type, string color)
        {
            var e = Run(text);
            Assert.AreEqual(count, e.State.Objects.Count);
            Assert.IsTrue(e.State.Objects.All(o => o.Type == type && o.Color == color));
        }

        [TestCase("add a lamp on the table", RelationKind.On)]
        [TestCase("put a book under the table", RelationKind.Under)]
        [TestCase("place a chair to the left of the table", RelationKind.LeftOf)]
        [TestCase("add a plant on the right side of the table", RelationKind.RightOf)]
        [TestCase("put a sofa in front of the table", RelationKind.InFront)]
        [TestCase("add a tv behind the table", RelationKind.Behind)]
        [TestCase("add a bush next to the table", RelationKind.Near)]
        [TestCase("add a rock between the table and the bed", RelationKind.Between)]
        [TestCase("four chairs around the table", RelationKind.Around)]
        public void Relations(string text, RelationKind kind)
        {
            var e = Run("add a table", "add a bed 3 meters to the right of the table", text);
            Assert.IsTrue(e.State.Objects.Skip(2).All(o => o.Relation == kind));
        }

        [Test] public void Distance()
        {
            var e = Run("add a table", "add a chair two meters to the left of the table");
            Assert.AreEqual(2, Bounds3.FlatGap(Get(e, "chair").Bounds, Get(e, "table").Bounds), 0.05);
        }

        [Test] public void Chained()
        {
            var e = Run("add a table with a lamp on it and four chairs around it, then add a red rug and make the lamp blue");
            Assert.AreEqual(7, e.State.Objects.Count);
            Assert.AreEqual("blue", Get(e, "lamp").Color);
        }

        [Test] public void PronounSkipsToSupport() => Assert.AreEqual(1, Get(Run("add a table", "put a lamp on it and a book on it"), "book").SupportId);
        [Test] public void SharedPlacement() => Assert.IsTrue(Run("add a table", "put a lamp and a book on the table").State.Objects.Skip(1).All(o => o.SupportId == 1));

        [Test] public void MovingCarriesDependents()
        {
            var e = Run("add a table", "put a lamp on it", "put four chairs around the table");
            var d0 = Get(e, "lamp").Position - Get(e, "table").Position;
            e.Execute("move the table 3 meters left"); Sane(e, "move");
            Assert.AreEqual(-3, Get(e, "table").Position.X, 0.01);
            var d1 = Get(e, "lamp").Position - Get(e, "table").Position;
            Assert.AreEqual(d0.X, d1.X, 0.01); Assert.AreEqual(d0.Z, d1.Z, 0.01);
            Assert.IsTrue(e.State.Objects.Where(o => o.Type == "chair").All(c => c.Position.X < 0));
            Assert.IsTrue(e.Execute("rotate the table 90 degrees").Ok); Sane(e, "rotate");
            Assert.IsTrue(e.Execute("make the table bigger").Ok); Sane(e, "resize");
        }

        [Test] public void DeletingSupportDropsObjects()
        {
            var e = Run("add a table", "put a lamp on it", "delete the table");
            Assert.AreEqual(0, Get(e, "lamp").Position.Y);
        }

        [Test] public void MoveNextToOwnDependent()
        {
            var e = Run("add a table", "add a chair next to the table", "move the table to the left of the chair");
            Assert.AreEqual(RelationKind.LeftOf, Get(e, "table").Relation);
        }

        [Test] public void Edits()
        {
            var e = Run("add three chairs", "paint chair 2 green", "make the green one bigger", "turn it 45 degrees", "remove chair 1");
            Assert.AreEqual(2, e.State.Objects.Count);
            Assert.AreEqual(1.3f, Get(e, "chair", 2).Scale, 0.01); Assert.AreEqual(45, Get(e, "chair", 2).Yaw, 0.01);
            Run("add a sofa", "add a tv behind the sofa", "turn the sofa to face the tv", "turn it around", "turn the tv red");
            Run("add a table", "add a chair", "delete the table and the chair");
            Assert.AreEqual(0, Run("add a table and 2 chairs", "delete everything").State.Objects.Count);
        }

        [Test] public void MovesExistingWithPut() => Assert.AreEqual(2, Run("add a table", "add a lamp", "put the lamp on the table").State.Objects.Count);

        [Test] public void UndoRedo()
        {
            var e = Run("add a table", "add a chair and a lamp", "undo");
            Assert.AreEqual(1, e.State.Objects.Count);
            e.Execute("redo"); Assert.AreEqual(3, e.State.Objects.Count);
        }

        [Test] public void SaveLoad() => Assert.AreEqual(2, Run("add 2 cubes", "save as demo", "clear the scene", "load demo").State.Objects.Count);

        [Test] public void Layouts()
        {
            Run("add five trees in a row", "add six cubes in a circle", "add nine cones in a grid");
            Run("add a table", "put three books in a row on the table");
            var e = Run("add four chairs", "arrange the chairs in a row");
            Assert.AreEqual(1, e.State.Objects.Select(o => System.Math.Round(o.Position.Z, 2)).Distinct().Count());
        }

        [TestCase("", ErrorKind.Empty)]
        [TestCase("what is the weather", ErrorKind.NotUnderstood)]
        [TestCase("don't add a chair", ErrorKind.NotUnderstood)]
        [TestCase("add a mermaid", ErrorKind.UnknownObject)]
        [TestCase("add a mermaid on the table", ErrorKind.UnknownObject)]
        [TestCase("delete the sofa", ErrorKind.MissingReference)]
        [TestCase("put a cup on the sofa", ErrorKind.MissingReference)]
        [TestCase("delete the chair", ErrorKind.AmbiguousReference)]
        [TestCase("put a car on the table", ErrorKind.ImpossiblePlacement)]
        [TestCase("put a cup on the lamp", ErrorKind.ImpossiblePlacement)]
        [TestCase("put a tree under the table", ErrorKind.ImpossiblePlacement)]
        [TestCase("put a cube above the table", ErrorKind.ImpossiblePlacement)]
        [TestCase("move the table on the lamp", ErrorKind.ImpossiblePlacement)]
        [TestCase("move the lamp 5 meters left", ErrorKind.ImpossiblePlacement)]
        [TestCase("put 30 cubes on the table", ErrorKind.NoSpace)]
        [TestCase("add zero chairs", ErrorKind.InvalidValue)]
        [TestCase("add 1000 chairs", ErrorKind.InvalidValue)]
        [TestCase("make the table 100 times bigger", ErrorKind.InvalidValue)]
        [TestCase("paint the table plaid", ErrorKind.InvalidValue)]
        [TestCase("add a sofa and delete the car", ErrorKind.MissingReference)]
        [TestCase("move the table", ErrorKind.NotUnderstood)]
        public void Rejects(string text, ErrorKind kind)
        {
            var e = Run("add a table", "add two chairs", "put a lamp on the table");
            Fails(e, text, kind);
        }

        [TestCase("make it night", "night", "clear")]
        [TestCase("make it a snowy night", "night", "snow")]
        [TestCase("let it rain", "noon", "rain")]
        [TestCase("change the weather to storm", "noon", "storm")]
        public void TimeAndWeather(string text, string time, string weather)
        {
            var e = Run(text); Assert.AreEqual(time, e.State.Time); Assert.AreEqual(weather, e.State.Weather);
            e.Execute("undo"); Assert.AreEqual("noon", e.State.Time); Assert.AreEqual("clear", e.State.Weather);
        }

        [TestCase("add a night lamp", 1)]
        [TestCase("add a snowman", 1)]
        [TestCase("add a snowman and make it night", 1)]
        public void WeatherWordsInsideNames(string text, int objects) => Assert.AreEqual(objects, Run(text).State.Objects.Count);

        [Test] public void SurroundsTheTable()
        {
            var e = Run("add a table", "surround the table with chairs"); var t = Get(e, "table"); var chairs = e.State.Objects.Where(o => o.Type == "chair").ToList();
            Assert.GreaterOrEqual(chairs.Count, 4);
            Assert.IsTrue(chairs.Any(c => c.Position.X < t.Position.X) && chairs.Any(c => c.Position.X > t.Position.X) && chairs.Any(c => c.Position.Z < t.Position.Z) && chairs.Any(c => c.Position.Z > t.Position.Z));
            Sane(e, "surround");
        }

        [Test] public void FlippingDropsWhatWasOnTop()
        {
            var e = Run("add a table", "put a lamp on the table", "flip the table"); Assert.AreEqual(Pose.UpsideDown, Get(e, "table").Pose); Assert.AreEqual(0, Get(e, "lamp").SupportId); Sane(e, "flip");
            e.Execute("flip the table"); Assert.AreEqual(Pose.Upright, Get(e, "table").Pose);
        }

        [Test] public void BuildingsHaveFloors()
        {
            var e = Run("add a 3 floor building", "add a ten floor building"); var b = e.State.Objects; Assert.AreEqual(3, b[0].Floors); Assert.AreEqual(10, b[1].Floors); Assert.Greater(b[1].Size.Y, b[0].Size.Y * 2);
        }

        [Test] public void LampsSpreadAlongAStreet()
        {
            var e = Run("add a street", "add three streetlights behind the street"); var l = e.State.Objects.Where(o => o.Type == "streetlight").OrderBy(o => o.Position.X).ToList();
            float a = l[1].Position.X - l[0].Position.X, b = l[2].Position.X - l[1].Position.X; Assert.AreEqual(a, b, .05f); Assert.Greater(a, 1.5f); Sane(e, "street");
        }

        [TestCase("stretch the table out", 1)]
        [TestCase("take the table out", 0)]
        public void OutDoesNotAlwaysMeanDelete(string text, int left) => Assert.AreEqual(left, Run("add a table", text).State.Objects.Count);

        [Test] public void EveryRecipeBuilds()
        {
            foreach (var name in Recipes.Names.Values.Distinct()) { var e = new SceneEngine(); var r = e.Execute("build a " + name); Assert.IsTrue(r.Ok, name + ": " + r.Message); Assert.Greater(e.State.Objects.Count, 3, name); Sane(e, name); }
        }

        [TestCase(-79, -50)]
        [TestCase(-79, -62)]
        [TestCase(-55, -30)]
        public void SpeechGateHearsQuietMicrophones(int noise, int speech)
        {
            var rnd = new System.Random(3); var g = new SpeechGate(); var block = new float[320]; double n = System.Math.Pow(10, noise / 20.0), v = System.Math.Pow(10, speech / 20.0);
            for (int i = 0; i < 100; i++) { for (int k = 0; k < 320; k++) block[k] = (float)(n * (rnd.NextDouble() * 2 - 1) * 1.7); g.Feed(block); }
            Assert.IsFalse(g.Heard, "room noise is not speech");
            for (int k = 0; k < 320; k++) block[k] = (float)(v * 1.4 * System.Math.Sin(k * .15)); Assert.IsTrue(g.Feed(block));
        }

        static SceneEngine Road() { var e = new SceneEngine(); foreach (var c in new[] { "add a street", "add a building behind the street", "add a building in front of the street" }) Assert.IsTrue(e.Execute(c).Ok, c); return e; }
        static SceneObject Street(SceneEngine e) => e.State.Objects.First(o => o.Type == "street");
        static bool Clear(SceneEngine e) => e.State.Objects.Where(o => o.Type == "building").All(b => e.State.Objects.Where(r => r.Def.Road).All(r => Bounds3.FlatGap(b.Bounds, r.Bounds) > 0));

        [TestCase("extend the road so its a very long road", 120)]
        [TestCase("extent the road so it's a very long road", 120)]
        [TestCase("make the road very long", 120)]
        [TestCase("make it a very long road", 120)]
        [TestCase("extend the road", 18)]
        [TestCase("make the road longer", 18)]
        [TestCase("make the road twice as long", 24)]
        [TestCase("extend the road by 5 meters", 17)]
        [TestCase("make the road 30 meters long", 30)]
        [TestCase("shorten the road", 8)]
        public void RoadsChangeLengthOnly(string text, float metres)
        {
            var e = Road(); var r = e.Execute(text); Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(metres, Street(e).Size.X, 0.1f); Assert.AreEqual(9, Street(e).Size.Z, 0.01f); Sane(e, text);
        }

        [Test] public void CarsFitOnAnExtendedRoad()
        {
            var e = new SceneEngine(); foreach (var c in new[] { "add a very long road", "add 4 cars on the road", "make the road longer", "make the road shorter" }) { e.Execute(c); Sane(e, c); }
            Assert.IsTrue(e.State.Objects.Where(o => o.Type == "car").All(o => o.SupportId == Street(e).Id));
        }

        [TestCase("move building 1 forward")]
        [TestCase("move building 1 6 meters forward")]
        [TestCase("add 6 buildings")]
        [TestCase("move the buildings so they are not on the road or the building")]
        public void BuildingsStayOffTheRoad(string text) { var e = Road(); e.Execute(text); Assert.IsTrue(Clear(e), text); Sane(e, text); }

        [TestCase("move the building and make it on both sides of the road")]
        [TestCase("put the buildings on both sides of the road")]
        public void BothSidesUsesTheExistingBuildings(string text)
        {
            var e = Road(); var r = e.Execute(text); Assert.IsTrue(r.Ok, r.Message); var b = e.State.Objects.Where(o => o.Type == "building").ToList();
            Assert.AreEqual(2, b.Count); Assert.Less(b.Min(o => o.Position.Z), Street(e).Position.Z); Assert.Greater(b.Max(o => o.Position.Z), Street(e).Position.Z); Sane(e, text);
        }

        [Test] public void AcrossTheStreetChangesSides()
        {
            var e = new SceneEngine(); e.Execute("add a street"); e.Execute("add a house behind the street"); var h = e.State.Objects.Last().Id;
            Assert.IsTrue(e.Execute("move the house across the street").Ok); Assert.Less(e.State.Find(h).Position.Z, 0); Sane(e, "across");
        }

        [TestCase("move it front")]
        [TestCase("move it forwar")]
        public void ForwardInOtherWords(string text) { var e = new SceneEngine(); e.Execute("add a table"); float z = e.State.Objects[0].Position.Z; Assert.IsTrue(e.Execute(text).Ok); Assert.Less(e.State.Objects[0].Position.Z, z); }

        // ---- several instructions in one sentence ----

        static List<SceneObject> All(SceneEngine e, string type) => e.State.Objects.Where(o => o.Type == type).ToList();
        static float Gap(SceneObject a, SceneObject b) => Bounds3.FlatGap(a.Bounds, b.Bounds);

        [Test] public void BuildingsBothSidesWithLitWalkways()
        {
            var e = Run("build a street", "add a building behind the street", "move and rotate that building and duplicate it on both sides of the main road having a walkway up to each building with streetlights on each side of the walkway");
            var road = Street(e); var b = All(e, "building"); var w = All(e, "walkway"); var lights = All(e, "streetlight");
            Assert.AreEqual(2, b.Count); Assert.AreEqual(2, w.Count); Assert.Less(b[0].Position.Z * b[1].Position.Z, 0);
            foreach (var x in b) Assert.AreEqual(1, w.Count(p => Gap(p, x) < 0.6f && Gap(p, road) < 0.6f), "one walkway from the road to each building");
            foreach (var p in w) { var near = lights.Where(l => Gap(l, p) < 1.5f).ToList(); Assert.IsTrue(near.Any(l => l.Position.X < p.Position.X) && near.Any(l => l.Position.X > p.Position.X), "lights on both sides of the walkway"); }
        }

        [Test] public void EachHouseGetsItsOwn()
        {
            var e = Run("make a road and put 4 houses along it each with a driveway and a car parked in the driveway");
            Assert.AreEqual(4, All(e, "house").Count); Assert.AreEqual(4, All(e, "walkway").Count); Assert.AreEqual(4, All(e, "car").Select(c => c.SupportId).Distinct().Count());
        }

        [Test] public void ItMeansTheTableNotTheChairs()
        {
            var e = Run("add a table", "surround it with 6 chairs and put a lamp on it and paint the chairs white");
            Assert.AreEqual(All(e, "table")[0].Id, All(e, "lamp")[0].SupportId); Assert.IsTrue(All(e, "chair").All(c => c.Color == "white")); Assert.AreNotEqual("white", All(e, "table")[0].Color);
        }

        [Test] public void CandlesGoOnEveryTable()
        {
            var e = Run("add 3 tables", "put two chairs at each table and a candle on each one");
            Assert.AreEqual(6, All(e, "chair").Count); Assert.AreEqual(3, All(e, "candle").Select(c => c.SupportId).Distinct().Count()); Assert.IsTrue(All(e, "candle").All(c => e.State.Find(c.SupportId).Type == "table"));
        }

        [Test] public void OneInEveryGap() { var e = Run("add 5 trees in a row", "add a bush between each tree"); Assert.AreEqual(4, All(e, "bush").Count); }

        [Test] public void FencedHouseWithGate()
        {
            var e = Run("add a house and fence it in and add a gate in the front"); var h = All(e, "house")[0]; var g = All(e, "gate")[0];
            Assert.Less(g.Position.Z, h.Bounds.Min.Z); Assert.IsTrue(All(e, "fence").Any(f => f.Position.Z > h.Bounds.Max.Z) && All(e, "fence").Any(f => f.Position.X < h.Bounds.Min.X) && All(e, "fence").Any(f => f.Position.X > h.Bounds.Max.X));
        }

        [Test] public void CornersBelongToTheRoom()
        {
            var e = Run("okay so i want a living room with a big red sofa facing the tv and a coffee table in between them with a plant in the corner");
            Assert.AreEqual(1, All(e, "sofa").Count); Assert.AreEqual("red", All(e, "sofa")[0].Color); Assert.IsTrue(e.State.Objects.All(o => Math.Abs(o.Position.X) < 8 && Math.Abs(o.Position.Z) < 8), "the room stays together");
            Assert.IsTrue(Math.Abs(All(e, "plant")[0].Position.X) > 3 && Math.Abs(All(e, "plant")[0].Position.Z) > 3);
        }

        [Test] public void BesideTheRoadIsAlongIt() { var e = Run("add a road", "add a gas station next to the road"); var g = All(e, "gas station")[0]; Assert.Greater(Math.Abs(g.Position.Z), Street(e).Size.Z / 2); Assert.Less(Math.Abs(g.Position.X), Street(e).Size.X / 2); }

        [TestCase("copy it twice and make the copies red", 3, 2)]
        [TestCase("duplicate it 3 times and line them up in a row", 4, 0)]
        public void CopiesAreRemembered(string text, int count, int red) { var e = Run("add a chair", text); Assert.AreEqual(count, All(e, "chair").Count); Assert.AreEqual(red, All(e, "chair").Count(c => c.Color == "red")); }

        [Test] public void SaySameThingAgain() { var e = Run("add 2 houses", "make the first one red and the second one blue", "swap them", "same thing for the colors"); Assert.AreEqual("blue", All(e, "house")[0].Color); Assert.AreEqual("red", All(e, "house")[1].Color); }

        [Test] public void WeatherInTheMiddleOfASentence() { var e = Run("add a road then add two trees behind it and make it night and add street lights along the road"); Assert.AreEqual("night", e.State.Time); Assert.IsNotEmpty(All(e, "streetlight")); }

        [Test] public void EveryObjectCanBeAdded()
        {
            foreach (var t in Catalog.Types.Keys)
            {
                var e = new SceneEngine(); if (t == "crosswalk") e.Execute("add a street"); if (Catalog.Get(t).Floats) e.Execute("add a pond");
                var r = e.Execute("add a " + t); Assert.IsTrue(r.Ok, t + ": " + r.Message); Assert.IsTrue(e.State.Objects.Any(o => o.Type == t), t); Sane(e, t);
            }
        }

        [Test] public void EveryExampleInTheGuideWorks()
        {
            var wrong = new List<string>();
            foreach (var entry in Guide.Keywords) foreach (var x in entry.Examples)
            {
                var e = Run(Guide.Practice); var r = e.Execute(x); if (!r.Ok) { e = Run(); r = e.Execute(x); } // whole scenes need the room to themselves
                if (!r.Ok || r.Notes.Any(n => n.StartsWith("Ignored") || n.StartsWith("Read") || n.StartsWith("Skipped"))) wrong.Add(x + ": " + r.Message + " " + string.Join(" ", r.Notes)); else try { Sane(e, x); } catch (AssertionException a) { wrong.Add(a.Message); }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test] public void EveryObjectIsListedInTheGuide() { var listed = Catalog.Groups.SelectMany(g => g.Ids).ToList(); CollectionAssert.AreEquivalent(Catalog.Types.Keys, listed); }

        [Test] public void RandomScenesStayConsistent()
        {
            var rnd = new System.Random(7);
            var types = Catalog.Types.Keys.ToList();
            string[] rel = { "on", "under", "left of", "right of", "in front of", "behind", "next to" };
            string[] edit = { "move {0} 1 meter left", "rotate {0} 90 degrees", "make {0} bigger", "delete {0}", "move {0} next to {1}", "move {0} on {1}" };
            for (int scene = 0; scene < 15; scene++)
            {
                var e = new SceneEngine();
                for (int i = 0; i < 25; i++)
                {
                    string Pick() => e.State.Objects.Count == 0 ? "table 1" : e.State.Objects[rnd.Next(e.State.Objects.Count)].Name;
                    var c = rnd.Next(3) > 0 ? $"add a {types[rnd.Next(types.Count)]} {rel[rnd.Next(rel.Length)]} {Pick()}" : string.Format(edit[rnd.Next(edit.Length)], Pick(), Pick());
                    if (e.State.Objects.Count == 0) c = "add a table";
                    var r = e.Execute(c);
                    Assert.AreNotEqual(ErrorKind.NotUnderstood, r.Error, c);
                    Sane(e, $"scene {scene}: {c}");
                }
            }
        }
    }
}
