using System.Collections.Generic;

namespace SceneSpeak.Core
{
    public enum Op { Add, Move, MoveBy, Rotate, Face, Resize, Recolor, Delete, Duplicate, Undo, Redo, Clear, Save, Load, Help, Tip, Swap, Replace, AddScene, Repeat, Ask, Floors, Ambience, Path, Walk, Same, Meant, Spread, Match, View, Tidy, Lanes, Sink }

    public enum ErrorKind { None, Empty, NotUnderstood, UnknownObject, MissingReference, AmbiguousReference, ImpossiblePlacement, NoSpace, InvalidValue }

    /// <summary>A phrase that points at something already in the scene.</summary>
    public sealed class Ref
    {
        public string Type;            // null: any type
        public string Color;
        public int Number;             // "chair 2"
        public int Ordinal;            // 1 first, -1 last, 99 the middle one
        public int Count;              // "the two chairs"
        public bool Pronoun, Plural, All, Definite, Indefinite;
        public string SizeWord;        // "big" / "small": picks the largest / smallest
        public string Called;          // the word used, when it is more particular than the type: "coffee table"
        public string Family;          // "animals": a whole group of the catalogue
        public bool Each;              // "each house": one by one, not as a group
        public bool Most;              // "the tallest building"
        public int First;              // "the first two": 2, "the last three": -3
        public int Step;               // 2: "every other desk"
        public List<Placement> Filters = new List<Placement>();
        /// <summary>"the left chair": the one furthest that way.</summary>
        public string Side;
        public bool OneOf;             // "one of them"
        public bool Other;             // "the other chairs": not the ones just mentioned
        public List<Ref> Excepts = new List<Ref>();
        public string Text = "";
        /// <summary>Not said: "with a lamp" belongs to whatever was just mentioned.</summary>
        public bool Implied;
    }

    public sealed class Placement
    {
        public RelationKind Kind;
        public List<Ref> Refs = new List<Ref>();
        public float Distance = -1;
        public Layout Layout;
        /// <summary>Which corner: any of "left", "right", "front", "back".</summary>
        public string Corner = "";
        /// <summary>"off the table": the reference says where it is now, and it should end up on the floor.</summary>
        public bool Off;
        /// <summary>"to the table", "with a lamp": on it when it fits there, around it for seats, otherwise beside it.</summary>
        public bool Loose;
        /// <summary>Special places: "viewer front", "roof", "end", "toward", "opposite".</summary>
        public string How = "";
        /// <summary>The words that were used, where "inside" and "on" differ.</summary>
        public string Word = "";
        /// <summary>"every 4 metres", "3 metres apart".</summary>
        public float Every = -1;
        /// <summary>Along a road or path: 1 side, 2 sides, or 0 to decide by how many there are.</summary>
        public int Sides;
        /// <summary>"in 2 rows"; negative for columns, 0 for a square block.</summary>
        public int Rows;
    }

    public sealed class Command
    {
        public Op Op;
        // Add
        public string Type, Color;
        public int Count = 1;
        public bool Tall;              // "taller", "twice as tall": about the height only
        public float Scale = 1;
        /// <summary>"put the lamp ...": moves an existing lamp when there is one.</summary>
        public bool MayMoveExisting;
        public bool Vague;             // "chairs" without a number: the engine picks a sensible count
        public bool Fill;              // as many as fit, up to a limit
        public bool With, WithMore;    // "a table with a lamp and a vase"
        public Pose Pose; public bool Toggle;
        public float Length = 1;       // roads
        public int Lanes; public bool Bikes; // "a 4 lane road with bike lanes"
        public bool PerSide;           // "3 on each side"
        public int Floors;             // -1: a different number for each
        public Ref ColorFrom;          // "the same colour as the sofa"
        // Editing
        public List<Ref> Targets = new List<Ref>();
        public Placement Place;
        public float Amount;
        public Vec3 Direction;
        public Ref FaceTarget;
        public string Name;
        public string Called;          // "coffee table": remembered, so "the coffee table" finds it again
        public bool Inner;             // "each with a garden": belongs to what was added last
        public int Inward;             // 1: facing the middle, -1: facing away from it
        /// <summary>What to do instead when the targets don't exist yet.</summary>
        public List<Command> Otherwise;
    }

    public sealed class ParseResult
    {
        public List<Command> Commands = new List<Command>();
        public ErrorKind Error;
        public string Message;
        public List<string> Notes = new List<string>();
        public string Word;            // the thing it has never heard of, when that is what went wrong
        public bool Ok => Error == ErrorKind.None;
    }
}
