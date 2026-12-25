using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SceneSpeak.Core
{
    public sealed class BenchCase
    {
        public string Category, Setup, Command;
        public ErrorKind Expected;
        public Func<SceneState, bool> Check;
    }

    public sealed class BenchRow
    {
        public BenchCase Case; public bool Passed; public string Detail; public double ParseMs, SolveMs, LlmMs; public string Rewrite;
        public double TotalMs => ParseMs + SolveMs + LlmMs;
    }

    public sealed class SpatialRow
    {
        public string Method; public int Requested, Placed, RelationOk, Supported, Overlapping, Consistent, AfterEditTotal, AfterEditOk; public List<double> Ms = new List<double>();
    }

    /// <summary>Labelled commands with machine-checked outcomes, plus a random-scene comparison against a fixed-offset baseline.</summary>
    public static class Benchmark
    {
        // ---- helpers used by the expected outcomes ----
        static int N(SceneState s, string t) => s.Objects.Count(o => o.Type == t);
        static SceneObject G(SceneState s, string t, int n = 1) => s.Objects.FirstOrDefault(o => o.Type == t && o.Number == n);
        static bool Rel(SceneState s, string a, RelationKind k, params string[] b)
        {
            var o = G(s, a); var refs = b.Select(x => G(s, x)).ToList();
            return o != null && refs.All(r => r != null) && RelationChecker.Holds(o, k, refs);
        }

        static IEnumerable<BenchCase> C(string category, string setup, params object[] pairs)
        {
            for (int i = 0; i < pairs.Length; i += 2)
                yield return new BenchCase { Category = category, Setup = setup, Command = (string)pairs[i], Expected = pairs[i + 1] is ErrorKind e ? e : ErrorKind.None, Check = pairs[i + 1] as Func<SceneState, bool> };
        }
        /// <summary>Stands in a corner or against a wall of the room.</summary>
        static bool AtEdge(SceneState s, string t) { var o = G(s, t); return s.Room > 0 && (RelationChecker.Holds(o, RelationKind.Corner, new SceneObject[0], s.Room) || RelationChecker.Holds(o, RelationKind.Wall, new SceneObject[0], s.Room)); }
        static Func<SceneState, bool> F(Func<SceneState, bool> f) => f;

        public static List<BenchCase> Labelled()
        {
            var l = new List<BenchCase>();
            l.AddRange(C("Spawn", "",
                "add a table", F(s => N(s, "table") == 1 && s.Objects.Count == 1),
                "create a red cube", F(s => G(s, "cube")?.Color == "red"),
                "add three chairs", F(s => N(s, "chair") == 3),
                "spawn 5 green trees", F(s => N(s, "tree") == 5 && s.Objects.All(o => o.Color == "green")),
                "I want a big blue sofa", F(s => G(s, "sofa")?.Color == "blue" && G(s, "sofa").Scale > 1),
                "please add a tiny vase", F(s => G(s, "vase")?.Scale < 1),
                "give me a couple of lamps", F(s => N(s, "lamp") == 2),
                "add a couch and a television", F(s => N(s, "sofa") == 1 && N(s, "tv") == 1),
                "add a table, two chairs and a rug", F(s => N(s, "table") == 1 && N(s, "chair") == 2 && N(s, "rug") == 1),
                "make a dark blue car", F(s => G(s, "car")?.Color == "dark blue"),
                "add a tabel", F(s => N(s, "table") == 1),
                "add six cubes in a circle", F(s => N(s, "cube") == 6 && s.Objects.Select(o => Math.Round(Vec3.FlatDistance(o.Position, s.Objects.Aggregate(new Vec3(), (a, b) => a + b.Position * (1f / 6))), 1)).Distinct().Count() == 1),
                "put four trees in a row", F(s => N(s, "tree") == 4 && s.Objects.All(o => Math.Abs(o.Position.Z - s.Objects[0].Position.Z) < 0.01f)),
                "add nine cones in a grid", F(s => N(s, "cone") == 9 && s.Objects.Select(o => Math.Round(o.Position.X, 2)).Distinct().Count() == 3)));
            const string room = "add a table; add a sofa 2 meters behind the table";
            l.AddRange(C("Spatial", room,
                "put a lamp on the table", F(s => Rel(s, "lamp", RelationKind.On, "table")),
                "add a book on top of the table", F(s => Rel(s, "book", RelationKind.On, "table")),
                "place a cube under the table", F(s => Rel(s, "cube", RelationKind.Under, "table")),
                "add a chair to the left of the table", F(s => Rel(s, "chair", RelationKind.LeftOf, "table")),
                "add a plant on the right side of the table", F(s => Rel(s, "plant", RelationKind.RightOf, "table")),
                "put a bench in front of the table", F(s => Rel(s, "bench", RelationKind.InFront, "table")),
                "add a shelf behind the sofa", F(s => Rel(s, "shelf", RelationKind.Behind, "sofa")),
                "add a lamp next to the sofa", F(s => Rel(s, "lamp", RelationKind.Near, "sofa")),
                "put a rock near the table", F(s => Rel(s, "rock", RelationKind.Near, "table")),
                "add a plant between the table and the sofa", F(s => Rel(s, "plant", RelationKind.Between, "table", "sofa")),
                "place four chairs around the table", F(s => N(s, "chair") == 4 && RelationChecker.Encircles(s.Objects.Where(o => o.Type == "chair").ToList(), G(s, "table"))),
                "six chairs around the table", F(s => N(s, "chair") == 6 && RelationChecker.Encircles(s.Objects.Where(o => o.Type == "chair").ToList(), G(s, "table"))),
                "add a chair 2 meters to the left of the table", F(s => Rel(s, "chair", RelationKind.LeftOf, "table") && Math.Abs(Bounds3.FlatGap(G(s, "chair").Bounds, G(s, "table").Bounds) - 2) < 0.1f),
                "put a vase and a cup on the table", F(s => Rel(s, "vase", RelationKind.On, "table") && Rel(s, "cup", RelationKind.On, "table")),
                "put a lamp on the table and a book next to it", F(s => Rel(s, "lamp", RelationKind.On, "table") && Rel(s, "book", RelationKind.Near, "lamp")),
                "add a desk with a laptop on it", F(s => Rel(s, "laptop", RelationKind.On, "desk")),
                "put three books in a row on the table", F(s => N(s, "book") == 3 && s.Objects.Where(o => o.Type == "book").All(o => RelationChecker.Holds(o, RelationKind.On, new[] { G(s, "table") }))),
                "add a tree in the center of the room", F(s => Vec3.FlatDistance(G(s, "tree").Position, new Vec3()) <= 3)));
            const string set = "add a brown table; put a red lamp on the table; add a blue chair to the left of the table; add a green chair to the right of the table";
            l.AddRange(C("Edit", set,
                "make the table white", F(s => G(s, "table").Color == "white"),
                "paint the lamp yellow", F(s => G(s, "lamp").Color == "yellow"),
                "change the color of the blue chair to pink", F(s => G(s, "chair").Color == "pink"),
                "turn the lamp green", F(s => G(s, "lamp").Color == "green"),
                "move the table 2 meters back", F(s => Math.Abs(G(s, "table").Position.Z - 2) < 0.3f && Rel(s, "lamp", RelationKind.On, "table") && Rel(s, "chair", RelationKind.LeftOf, "table")),
                "move the blue chair in front of the table", F(s => Rel(s, "chair", RelationKind.InFront, "table")),
                "rotate the green chair 45 degrees", F(s => G(s, "chair", 2).Yaw != 0 && RelationChecker.CountOverlaps(s) == 0),
                "rotate the table by 90 degrees", F(s => Math.Abs(G(s, "table").Yaw) == 90 && Rel(s, "lamp", RelationKind.On, "table")),
                "make the lamp bigger", F(s => G(s, "lamp").Scale > 1.1f && Rel(s, "lamp", RelationKind.On, "table")),
                "make the lamp half as big", F(s => Math.Abs(G(s, "lamp").Scale - 0.5f) < 0.01f),
                "scale chair 1 to 150%", F(s => Math.Abs(G(s, "chair").Scale - 1.5f) < 0.01f),
                "delete the lamp", F(s => N(s, "lamp") == 0 && s.Objects.Count == 3),
                "remove the green chair", F(s => N(s, "chair") == 1 && G(s, "chair").Color == "blue"),
                "delete all the chairs", F(s => N(s, "chair") == 0 && s.Objects.Count == 2),
                "delete the table", F(s => N(s, "table") == 0 && G(s, "lamp").Position.Y == 0),
                "get rid of the lamp and the table", F(s => s.Objects.Count == 2),
                "put the lamp under the table", F(s => Rel(s, "lamp", RelationKind.Under, "table") && N(s, "lamp") == 1),
                "duplicate the blue chair", F(s => N(s, "chair") == 3),
                "make it red", F(s => G(s, "chair", 2).Color == "red"),
                "undo", F(s => N(s, "chair") == 1),
                "clear the scene", F(s => s.Objects.Count == 0),
                "turn the blue chair to face the table", F(s => G(s, "chair").Yaw != 0 && RelationChecker.CountOverlaps(s) == 0),
                "delete the chair to the left of the table", F(s => N(s, "chair") == 1 && G(s, "chair", 2) != null),
                "make the blue chair red and the green chair white", F(s => G(s, "chair").Color == "red" && G(s, "chair", 2).Color == "white")));
            l.AddRange(C("Action", "add a table; put a lamp on the table; add a chair to the left of the table; add a red car",
                "surround the table with chairs", F(s => N(s, "chair") >= 5 && s.Objects.Count(o => o.Type == "chair" && RelationChecker.Holds(o, RelationKind.Near, new[] { G(s, "table") })) >= 4),
                "flip the table", F(s => G(s, "table").Pose == Pose.UpsideDown && G(s, "lamp").SupportId == 0),
                "turn the car upside down", F(s => G(s, "car").Pose == Pose.UpsideDown),
                "knock over the chair", F(s => G(s, "chair").Pose != Pose.Upright),
                "lay the chair on its side", F(s => G(s, "chair").Pose == Pose.OnSide),
                "replace the car with a truck", F(s => N(s, "car") == 0 && N(s, "truck") == 1),
                "swap the chair and the car", F(s => G(s, "car").Position.X < -.5f),
                "line up five cones", F(s => N(s, "cone") == 5 && s.Objects.Where(o => o.Type == "cone").Select(o => Math.Round(o.Position.Z, 2)).Distinct().Count() == 1),
                "stack four cubes", F(s => N(s, "cube") == 4 && s.Objects.Where(o => o.Type == "cube").Count(o => o.SupportId != 0) == 3),
                "scatter six rocks", F(s => N(s, "rock") == 6),
                "fill the room with trees", F(s => N(s, "tree") >= 8),
                "make everything blue", F(s => s.Objects.All(o => o.Color == "blue")),
                "put a chair on each side of the table", F(s => N(s, "chair") == 3),
                "make the chair face the car", F(s => Faces(s, "chair", "car")),
                "delete everything except the table", F(s => s.Objects.Count == 1 && N(s, "table") == 1)));
            l.AddRange(C("City", "add a street",
                "add a five floor building behind the street", F(s => G(s, "building").Floors == 5 && Rel(s, "building", RelationKind.Behind, "street")),
                "add three buildings with different floor levels behind the street", F(s => s.Objects.Where(o => o.Type == "building").Select(o => o.Floors).Distinct().Count() == 3),
                "put a red car on the street", F(s => Rel(s, "car", RelationKind.On, "street") && G(s, "car").Color == "red"),
                "add a bus and a car on the street", F(s => Rel(s, "bus", RelationKind.On, "street") && Rel(s, "car", RelationKind.On, "street")),
                "add three street lights behind the street", F(s => { var x = s.Objects.Where(o => o.Type == "streetlight").Select(o => o.Position.X).OrderBy(v => v).ToList(); return x.Count == 3 && Math.Abs(x[2] - 2 * x[1] + x[0]) < .1f; }),
                "add a traffic light in front of the street", F(s => Rel(s, "traffic light", RelationKind.InFront, "street")),
                "line the street with trees", F(s => s.Objects.Any(o => o.Type == "tree" && o.Position.Z > 0) && s.Objects.Any(o => o.Type == "tree" && o.Position.Z < 0)),
                "add a house to the right of the street", F(s => Rel(s, "house", RelationKind.RightOf, "street")),
                "add a hydrant and a stop sign in front of the street", F(s => N(s, "hydrant") == 1 && N(s, "sign") == 1)));
            l.AddRange(C("Scene", "",
                "build a city", F(s => N(s, "building") >= 4 && N(s, "street") >= 1 && N(s, "streetlight") >= 2),
                "make a park", F(s => N(s, "tree") >= 3), "set up a living room", F(s => N(s, "sofa") >= 1), "create a bedroom", F(s => N(s, "bed") >= 1),
                "build an intersection", F(s => N(s, "crossroad") == 1 && N(s, "traffic light") >= 2),
                "make it night", F(s => s.Time == "night"), "let it snow", F(s => s.Weather == "snow"), "it's a rainy evening", F(s => s.Weather == "rain" && s.Time == "sunset"),
                "make the ground sand", F(s => s.Ground == "sand"), "build a city at night in the rain", F(s => s.Time == "night" && s.Weather == "rain" && N(s, "building") >= 4)));
            l.AddRange(C("Invalid", "add a table; add two chairs; put a lamp on the table",
                "", ErrorKind.Empty, "hello how are you", ErrorKind.NotUnderstood, "what is the capital of France", ErrorKind.NotUnderstood, "blah blah blah", ErrorKind.NotUnderstood,
                "don't delete the table", ErrorKind.NotUnderstood, "move the table", ErrorKind.NotUnderstood, "put a cup on", ErrorKind.NotUnderstood, "make the table happy", ErrorKind.NotUnderstood,
                "add a mermaid", ErrorKind.UnknownObject, "add a submarine next to the table", ErrorKind.UnknownObject, "delete the violin", ErrorKind.UnknownObject, "put a cup on the accordion", ErrorKind.UnknownObject,
                "delete the sofa", ErrorKind.MissingReference, "put a cup on the desk", ErrorKind.MissingReference, "paint the red chair blue", ErrorKind.MissingReference, "delete chair 7", ErrorKind.MissingReference, "load nothing here", ErrorKind.MissingReference,
                "delete the chair", ErrorKind.AmbiguousReference, "put a book on the chair", ErrorKind.AmbiguousReference,
                "put a car on the table", ErrorKind.ImpossiblePlacement, "put a cup on the lamp", ErrorKind.ImpossiblePlacement, "put a sofa under the table", ErrorKind.ImpossiblePlacement, "put a book under the lamp", ErrorKind.ImpossiblePlacement,
                "move the table onto the lamp", ErrorKind.ImpossiblePlacement, "add a cube above the table", ErrorKind.ImpossiblePlacement, "move the lamp up", ErrorKind.ImpossiblePlacement, "move the table 400 meters left", ErrorKind.ImpossiblePlacement,
                "put 40 cubes on the table", ErrorKind.NoSpace, "add 0 chairs", ErrorKind.InvalidValue, "add 5000 chairs", ErrorKind.InvalidValue, "make the table 50 times bigger", ErrorKind.InvalidValue, "paint the table plaid", ErrorKind.InvalidValue));
            return l;
        }

        /// <summary>
        /// Natural phrasings written after the parser was finished and never used to tune it. Failures here are
        /// reported, not fixed. The ones marked NotUnderstood should be refused.
        /// </summary>
        public static List<BenchCase> Unseen() => C("Unseen", "add a brown table; put a lamp on the table; add a blue chair to the left of the table",
            "could we get another chair over by the table", F(s => N(s, "chair") == 2 && G(s, "chair", 2).SupportId == 0 && RelationChecker.Holds(G(s, "chair", 2), RelationKind.Near, new[] { G(s, "table") })),
            "I'd love a plant beside the table", F(s => Rel(s, "plant", RelationKind.Near, "table")),
            "the table should be black", F(s => G(s, "table").Color == "black"),
            "throw in a couple of rocks", F(s => N(s, "rock") == 2),
            "stick a mug on the table", F(s => Rel(s, "cup", RelationKind.On, "table")),
            "get the lamp out of here", F(s => N(s, "lamp") == 0),
            "swap the blue chair to red", F(s => G(s, "chair").Color == "red"),
            "I think the lamp needs to be larger", F(s => G(s, "lamp").Scale > 1),
            "surround the table with four benches", F(s => N(s, "bench") == 4),
            "lose the chair", F(s => N(s, "chair") == 0),
            "pop a book underneath the table", F(s => Rel(s, "book", RelationKind.Under, "table")),
            "we could use a rug", F(s => N(s, "rug") == 1),
            "spin the chair half way round", F(s => Math.Abs(Math.Abs(G(s, "chair").Yaw) - 180) < 100),
            "now recolour the table to white please", F(s => G(s, "table").Color == "white"),
            "set up a desk with a laptop and a cup on it", F(s => Rel(s, "laptop", RelationKind.On, "desk") && Rel(s, "cup", RelationKind.On, "desk")),
            "scoot the chair a bit to the left", F(s => G(s, "chair").Position.X < -1.2f),
            "how about a tree to the right of the table", F(s => Rel(s, "tree", RelationKind.RightOf, "table")),
            "wipe everything out", F(s => s.Objects.Count == 0),
            "park a car behind the table", F(s => Rel(s, "car", RelationKind.Behind, "table")),
            "place one more lamp on the table", F(s => N(s, "lamp") == 2),
            "add a comfy sofa facing the table", F(s => N(s, "sofa") == 1),
            "shift the table one metre to the right", F(s => G(s, "table").Position.X > 0.8f && Rel(s, "lamp", RelationKind.On, "table")),
            "bring the chair closer to the table", F(s => Rel(s, "chair", RelationKind.Near, "table")),
            "the lamp is too small", F(s => G(s, "lamp").Scale > 1),
            "tell me a joke", ErrorKind.NotUnderstood,
            "is the table heavy", ErrorKind.NotUnderstood,
            "play some music", ErrorKind.NotUnderstood,
            "I am hungry", ErrorKind.NotUnderstood).ToList();

        static bool Faces(SceneState s, string a, string b)
        {
            var o = G(s, a); var t = G(s, b); if (o == null || t == null) return false;
            float off = Math.Abs(SpatialSolver.YawTowards(t.Position - o.Position) - o.Yaw) % 360; return Math.Min(off, 360 - off) < 3;
        }

        /// <summary>
        /// Phrases written by a language model that was only told what each command should achieve. They were set aside
        /// before the parser was extended and never used to tune it.
        /// </summary>
        public static List<BenchCase> HeldOut() => C("Held-out", "add a table; put a lamp on the table; add a blue chair to the left of the table; add a sofa 1 meter to the right of the table",
            "Scatter some extra seats near the table.", F(s => N(s, "chair") >= 4),
            "Drop in some additional chairs for the table.", F(s => N(s, "chair") >= 4),
            "Toss in a bunch of new chairs near the table.", F(s => N(s, "chair") >= 4),
            "Insert multiple new chairs next to the table.", F(s => N(s, "chair") >= 4),
            "rotate that table 180 degrees on its axis", F(s => G(s, "table")?.Pose == Pose.UpsideDown),
            "invert the table geometry right now", F(s => G(s, "table")?.Pose == Pose.UpsideDown),
            "turn this table upside-down quickly", F(s => G(s, "table")?.Pose == Pose.UpsideDown),
            "have the editor flip the table vertically", F(s => G(s, "table")?.Pose == Pose.UpsideDown),
            "Make that lamp lie down flat.", F(s => G(s, "lamp") != null && G(s, "lamp").Pose != Pose.Upright),
            "Rotate the lamp ninety degrees.", F(s => G(s, "lamp") != null && G(s, "lamp").Pose != Pose.Upright),
            "Put the lamp down horizontally.", F(s => G(s, "lamp") != null && G(s, "lamp").Pose != Pose.Upright),
            "Turn the lamp onto its side like you'd drop a glass of water.", F(s => G(s, "lamp") != null && G(s, "lamp").Pose != Pose.Upright),
            "I'll drop a fern right beside that armchair", F(s => N(s, "plant") == 1 && Rel(s, "plant", RelationKind.Near, "sofa")),
            "add a bonsai tree by the seating area", F(s => N(s, "plant") == 1 && Rel(s, "plant", RelationKind.Near, "sofa")),
            "position a small shrub next to the sofa", F(s => N(s, "plant") == 1 && Rel(s, "plant", RelationKind.Near, "sofa")),
            "drop a pot with greenery right next to the couch", F(s => N(s, "plant") == 1 && Rel(s, "plant", RelationKind.Near, "sofa")),
            "Could you switch that sofa to red?", F(s => G(s, "sofa")?.Color == "red"),
            "Make the sofa red without renaming it.", F(s => G(s, "sofa")?.Color == "red"),
            "Update the sofa material to red fabric.", F(s => G(s, "sofa")?.Color == "red"),
            "Can you turn the sofa into red while keeping its name?", F(s => G(s, "sofa")?.Color == "red"),
            "Increase the size of the lamp.", F(s => G(s, "lamp")?.Scale > 1),
            "Let's bump up the dimensions on the lamp.", F(s => G(s, "lamp")?.Scale > 1),
            "Give the lamp a bit more scale.", F(s => G(s, "lamp")?.Scale > 1),
            "Just crank the lamp size way up.", F(s => G(s, "lamp")?.Scale > 1),
            "make the couch size smaller", F(s => G(s, "sofa")?.Scale < 1),
            "turn the furniture up to scale", F(s => G(s, "sofa")?.Scale < 1),
            "the sofa needs to be less bulky now", F(s => G(s, "sofa")?.Scale < 1),
            "go ahead and make the couch tighter", F(s => G(s, "sofa")?.Scale < 1),
            "get rid of the chair in there", F(s => N(s, "chair") == 0 && s.Objects.Count == 3),
            "just delete the chair", F(s => N(s, "chair") == 0 && s.Objects.Count == 3),
            "pull up the chair and cut it from the scene", F(s => N(s, "chair") == 0 && s.Objects.Count == 3),
            "wipe away the chair object", F(s => N(s, "chair") == 0 && s.Objects.Count == 3),
            "Shift that sofa slightly toward the left side.", F(s => G(s, "sofa")?.Position.X < 1.9f),
            "Drag the sofa in that direction, over here.", F(s => G(s, "sofa")?.Position.X < 1.9f),
            "Get the sofa over to the left margin.", F(s => G(s, "sofa")?.Position.X < 1.9f),
            "Just nudging the couch left would be nice.", F(s => G(s, "sofa")?.Position.X < 1.9f),
            "put the sofa where the table is now and vice versa", F(s => G(s, "table")?.Position.X > G(s, "sofa")?.Position.X),
            "flip them so they cross over each other", F(s => G(s, "table")?.Position.X > G(s, "sofa")?.Position.X),
            "get the table and sofa to swap sides in the scene", F(s => G(s, "table")?.Position.X > G(s, "sofa")?.Position.X),
            "just toggle their current positions", F(s => G(s, "table")?.Position.X > G(s, "sofa")?.Position.X),
            "Make a tower out of three boxes named CubeOne, CubeTwo, CubeThree.", F(s => N(s, "cube") == 3 && Stacked(s) == 2),
            "Stack up three more objects called the big cube, medium cube, and small cube.", F(s => N(s, "cube") == 3 && Stacked(s) == 2),
            "Create a vertical alignment of three prisms named C1, C2, and C3.", F(s => N(s, "cube") == 3 && Stacked(s) == 2),
            "Build a tall structure using three cubes stacked high up.", F(s => N(s, "cube") == 3 && Stacked(s) == 2),
            "put that lamp in for a vase instead of swapping the whole thing", F(s => N(s, "lamp") == 0 && N(s, "vase") == 1),
            "oh hey can i turn this lamp into a vase while keeping the names?", F(s => N(s, "lamp") == 0 && N(s, "vase") == 1),
            "i need you to swap out that lamp for a vase without touching the object names", F(s => N(s, "lamp") == 0 && N(s, "vase") == 1),
            "quickly swap the lamp with a vase and don't forget to keep the object names", F(s => N(s, "lamp") == 0 && N(s, "vase") == 1),
            "Let's stick a bonsai tree into that empty spot near the bookshelf.", F(s => N(s, "plant") == 1 && AtEdge(s, "plant")),
            "Can you insert a flowering vine plant over there by the window?", F(s => N(s, "plant") == 1 && AtEdge(s, "plant")),
            "Would it be okay if I dropped a leafy shrub into the top-right corner?", F(s => N(s, "plant") == 1 && AtEdge(s, "plant")),
            "Insert a small indoor garden pot right up against the wall there.", F(s => N(s, "plant") == 1 && AtEdge(s, "plant")),
            "scrape the floor of anything except naming tags", F(s => s.Objects.Count == 0),
            "get rid of every single model yet leave the identifiers alone", F(s => s.Objects.Count == 0),
            "strip the scene bare without deleting the reference strings", F(s => s.Objects.Count == 0),
            "purge all visible items keeping only the descriptive names", F(s => s.Objects.Count == 0),
            "Swivel the chair so it looks at the sofa.", F(s => Faces(s, "chair", "sofa")),
            "Turn the chair around to face the sofa.", F(s => Faces(s, "chair", "sofa")),
            "Point the chair at the sofa.", F(s => Faces(s, "chair", "sofa")),
            "Make the chair look at the sofa.", F(s => Faces(s, "chair", "sofa")),
            "Can you drop a fresh book onto the table?", F(s => Rel(s, "book", RelationKind.On, "table")),
            "Add a book object to the surface of the table please.", F(s => Rel(s, "book", RelationKind.On, "table")),
            "It looks like there's no book yet, can you add one on the table?", F(s => Rel(s, "book", RelationKind.On, "table")),
            "I need a copy of the chair right now.", F(s => N(s, "chair") == 2),
            "Clone the chair object if you can.", F(s => N(s, "chair") == 2),
            "Copy paste the chair into my scene.", F(s => N(s, "chair") == 2),
            "Can you just duplicate the chair for me?", F(s => N(s, "chair") == 2),
            "Let's add those elements to build out the whole living room layout.", F(s => s.Objects.Count >= 8),
            "Could you please generate the furniture and decor for a cozy living room?", F(s => s.Objects.Count >= 8),
            "Add everything needed to make this living room look realistic like real people would.", F(s => s.Objects.Count >= 8)).ToList();

        public static SceneEngine Prepare(BenchCase c)
        {
            var e = new SceneEngine();
            foreach (var cmd in c.Setup.Split(';')) if (cmd.Trim() != "") { var r = e.Execute(cmd); if (!r.Ok) throw new InvalidOperationException("Setup failed: " + cmd + ": " + r.Message); }
            return e;
        }

        public static BenchRow Judge(BenchCase c, SceneEngine e, SceneState before, CommandResult r)
        {
            bool sane = RelationChecker.CountOverlaps(e.State) == 0 && e.State.Objects.All(o => RelationChecker.Supported(e.State, o));
            bool ok = c.Check != null ? r.Ok && sane && c.Check(e.State)
                    : !r.Ok && ReferenceEquals(before, e.State) && (c.Category == "Unseen" || r.Error == c.Expected);
            return new BenchRow { Case = c, Passed = ok, ParseMs = r.ParseMs, SolveMs = r.SolveMs, Detail = r.Ok ? "OK: " + r.Message : r.Error + ": " + r.Message };
        }

        public static BenchRow Run(BenchCase c)
        {
            var e = Prepare(c); var before = e.State;
            return Judge(c, e, before, e.Execute(c.Command));
        }

        /// <summary>What the language model is told about the scene: the objects, where they are, and what "it" means.</summary>
        public static string Names(SceneState s)
        {
            string Where(SceneObject o)
            {
                var r = o.RefIds.Select(s.Find).Where(x => x != null).Select(x => x.Name).ToList(); if (r.Count == 0) return "";
                switch (o.Relation)
                {
                    case RelationKind.On: return " on " + r[0]; case RelationKind.Under: return " under " + r[0]; case RelationKind.LeftOf: return " left of " + r[0]; case RelationKind.RightOf: return " right of " + r[0];
                    case RelationKind.InFront: return " in front of " + r[0]; case RelationKind.Behind: return " behind " + r[0]; case RelationKind.Near: case RelationKind.Around: return " next to " + r[0];
                    default: return "";
                }
            }
            var it = s.Focus.Select(s.Find).Where(o => o != null).Select(o => o.Name).Take(6).ToList();
            if (s.Objects.Count > 40)
            {   // Too many to list one by one: kinds with their numbers, so that "leave only one church" can still be worked out.
                string Kind(IGrouping<string, SceneObject> g)
                {
                    var l = g.OrderBy(o => o.Id).ToList(); if (l.Count <= 4) return string.Join(", ", l.Select(o => o.Color + " " + o.Name + (o.RefIds.All(id => s.Find(id) is SceneObject r && s.Objects.Count(x => x.Type == r.Type) <= 4) ? Where(o) : "")));
                    return l.Count + " " + Lexicon.Pluralize(g.Key) + " (" + l[0].Name + " to " + l[l.Count - 1].Name + ")";
                }
                return string.Join(", ", s.Objects.GroupBy(o => o.Type).Take(60).Select(Kind)) + (it.Count > 0 ? ". It = " + string.Join(", ", it) : "");
            }
            return string.Join(", ", s.Objects.Take(40).Select(o => o.Color + " " + o.Name + Where(o))) + (it.Count > 0 ? ". It = " + string.Join(", ", it) : "");
        }

        /// <summary>The same case with the sentence offered to a language model once, under the same conditions as in the app.</summary>
        public static BenchRow RunWithModel(BenchCase c, IRewriter llm, bool claude = false)
        {
            var e = Prepare(c); var before = e.State; var r = e.Execute(c.Command); double ms = 0; string rewrite = null;
            if (r.WorthAsking(c.Command, claude))
            {
                bool partly = r.Partly; var names = Names(before); var clock = Stopwatch.StartNew();
                rewrite = llm.Rewrite(c.Command, names, r.Doubtful(c.Command) ? r.Message : null).GetAwaiter().GetResult();
                ms = clock.Elapsed.TotalMilliseconds;
                if (rewrite != null) r = Retry(e, r, rewrite, partly);
            }
            var row = Judge(c, e, before, r); row.LlmMs = ms; row.Rewrite = rewrite; return row;
        }

        /// <summary>Carries out a reworded sentence. When that fails, what the app had done or answered by itself stands.</summary>
        public static CommandResult Retry(SceneEngine e, CommandResult first, string reworded, bool partly)
        {
            if (partly) e.Execute("undo");
            var better = e.Execute(reworded, true); if (better.Ok || first.NeedsHelp) return better;
            if (partly) e.Execute("redo"); return first;
        }

        // ---- spatial comparison ----

        /// <summary>How many cubes rest on another cube, wherever the stack stands.</summary>
        static int Stacked(SceneState s) => s.Objects.Count(o => o.Type == "cube" && s.Objects.Any(b => b.Id == o.SupportId && b.Type == "cube"));

        static readonly string[] Anchors = { "table", "desk", "bench", "sofa", "bed", "cabinet", "tree" }, Small = { "lamp", "book", "cup", "vase", "laptop" }, Big = { "chair", "plant", "bush", "rock", "cube", "cylinder", "cone", "sphere" };
        static readonly string[] Sides = { "to the left of", "to the right of", "in front of", "behind", "next to" };

        public static List<SpatialRow> Spatial(int scenes, int seed = 2026)
        {
            var rows = new List<SpatialRow>();
            foreach (bool baseline in new[] { true, false })
            {
                var row = new SpatialRow { Method = baseline ? "Fixed offset" : "Solver" };
                for (int k = 0; k < scenes; k++)
                {
                    var rnd = new Random(seed + k); var e = new SceneEngine(); var anchors = new List<string>();
                    for (int i = 0; i < 4; i++) { string t = Anchors[rnd.Next(Anchors.Length)]; e.Execute("add a " + t); anchors.Add(e.State.Objects[i].Name); }
                    e.Solver.Baseline = baseline;
                    for (int i = 0; i < 12; i++)
                    {
                        string a = anchors[rnd.Next(4)], type = a.Split(' ')[0]; int pick = rnd.Next(100); string obj, rel;
                        if (pick < 35 && type != "tree") { obj = Small[rnd.Next(Small.Length)]; rel = "on"; }
                        else if (pick < 50 && (type == "table" || type == "desk" || type == "tree")) { obj = Small[rnd.Next(Small.Length)]; rel = "under"; }
                        else { obj = Big[rnd.Next(Big.Length)]; rel = Sides[rnd.Next(Sides.Length)]; }
                        row.Requested++;
                        var r = e.Execute($"add a {obj} {rel} {a}"); row.Ms.Add(r.ParseMs + r.SolveMs);
                        if (r.Ok) row.Placed++;
                    }
                    foreach (var o in e.State.Objects.Skip(4)) Count(row, e.State, o);
                    for (int i = 0; i < 3; i++) e.Execute(string.Format(new[] { "move {0} 1 meter left", "rotate {0} 90 degrees", "move {0} 1 meter forward" }[rnd.Next(3)], anchors[rnd.Next(4)]));
                    foreach (var o in e.State.Objects.Skip(4)) { row.AfterEditTotal++; if (Fine(e.State, o)) row.AfterEditOk++; }
                }
                rows.Add(row);
            }
            return rows;
        }

        static bool Overlaps(SceneState s, SceneObject o) => s.Objects.Any(x => x != o && x.Collides(o));
        static bool Fine(SceneState s, SceneObject o) => RelationChecker.Holds(s, o) && RelationChecker.Supported(s, o) && RelationChecker.InRoom(o) && !Overlaps(s, o);
        static void Count(SpatialRow r, SceneState s, SceneObject o)
        {
            if (RelationChecker.Holds(s, o)) r.RelationOk++;
            if (RelationChecker.Supported(s, o)) r.Supported++;
            if (Overlaps(s, o)) r.Overlapping++;
            if (Fine(s, o)) r.Consistent++;
        }

        // ---- reporting ----

        public static double Percentile(IEnumerable<double> values, double p)
        {
            var l = values.OrderBy(v => v).ToList();
            return l.Count == 0 ? 0 : l[(int)Math.Min(l.Count - 1, Math.Ceiling(p * l.Count) - 1)];
        }

        static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
        static string I(FormattableString f) => f.ToString(CultureInfo.InvariantCulture);

        public static string RowsCsv(IEnumerable<BenchRow> rows)
        {
            var sb = new StringBuilder("category,command,expected,passed,parse_ms,solve_ms,model_ms,rewrite,result\n");
            foreach (var r in rows) sb.Append(I($"{r.Case.Category},{Csv(r.Case.Command)},{(r.Case.Check != null ? "Success" : r.Case.Expected.ToString())},{r.Passed},{r.ParseMs:0.000},{r.SolveMs:0.000},{r.LlmMs:0.0},{Csv(r.Rewrite)},{Csv(r.Detail)}\n"));
            return sb.ToString();
        }

        public static string SpatialCsv(IEnumerable<SpatialRow> rows)
        {
            var sb = new StringBuilder("method,requested,placed,relation_ok,supported,overlapping,consistent,after_edit_total,after_edit_ok,mean_ms,p95_ms\n");
            foreach (var r in rows) sb.Append(I($"{r.Method},{r.Requested},{r.Placed},{r.RelationOk},{r.Supported},{r.Overlapping},{r.Consistent},{r.AfterEditTotal},{r.AfterEditOk},{r.Ms.Average():0.000},{Percentile(r.Ms, .95):0.000}\n"));
            return sb.ToString();
        }

        public static string Summary(List<BenchRow> labelled, List<BenchRow> unseen, List<BenchRow> held, List<BenchRow> assisted, List<SpatialRow> spatial, List<double> spawnMs)
        {
            var sb = new StringBuilder();
            foreach (var g in labelled.GroupBy(r => r.Case.Category)) sb.AppendLine(I($"{g.Key}: {g.Count(r => r.Passed)}/{g.Count()} ({100.0 * g.Count(r => r.Passed) / g.Count():0.0}%)"));
            sb.AppendLine(I($"All labelled: {labelled.Count(r => r.Passed)}/{labelled.Count} ({100.0 * labelled.Count(r => r.Passed) / labelled.Count:0.0}%)"));
            sb.AppendLine($"Free phrasings used in development, parser only: {unseen.Count(r => r.Passed)}/{unseen.Count}");
            sb.AppendLine(I($"Held-out phrasings, parser only: {held.Count(r => r.Passed)}/{held.Count} ({100.0 * held.Count(r => r.Passed) / held.Count:0.0}%)"));
            if (assisted != null) sb.AppendLine(I($"Held-out phrasings, with local model: {assisted.Count(r => r.Passed)}/{assisted.Count} ({100.0 * assisted.Count(r => r.Passed) / assisted.Count:0.0}%), used for {assisted.Count(r => r.LlmMs > 0)}, model mean {assisted.Where(r => r.LlmMs > 0).Select(r => r.LlmMs).DefaultIfEmpty(0).Average():0} ms"));
            sb.AppendLine(I($"Parse: mean {labelled.Average(r => r.ParseMs):0.00} ms, p95 {Percentile(labelled.Select(r => r.ParseMs), .95):0.00} ms"));
            sb.AppendLine(I($"Solve: mean {labelled.Average(r => r.SolveMs):0.00} ms, p95 {Percentile(labelled.Select(r => r.SolveMs), .95):0.00} ms"));
            if (spawnMs != null && spawnMs.Count > 0) sb.AppendLine(I($"Spawn: mean {spawnMs.Average():0.00} ms, p95 {Percentile(spawnMs, .95):0.00} ms"));
            foreach (var r in spatial) sb.AppendLine(I($"{r.Method}: placed {r.Placed}/{r.Requested}, consistent {100.0 * r.Consistent / Math.Max(1, r.Placed):0.0}%, overlapping {r.Overlapping}, after edits {100.0 * r.AfterEditOk / Math.Max(1, r.AfterEditTotal):0.0}%"));
            return sb.ToString();
        }
    }
}
