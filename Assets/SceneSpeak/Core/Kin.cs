using System.Collections.Generic;
using System.Linq;

namespace SceneSpeak
{
    /// <summary>
    /// Everyday words for things the app has no model of. They are never "corrected" into something else ("monkey" is not a
    /// misspelt donkey), and the answer offers the nearest things that can be added instead.
    /// </summary>
    public static class Kin
    {
        static readonly (string Words, string Kind, string Offer)[] Families =
        {
            ("monkey gorilla ape chimpanzee kangaroo koala panda bear lion tiger leopard cheetah wolf fox zebra rhino rhinoceros hippo hippopotamus deer moose reindeer buffalo squirrel rat mouse hamster hedgehog raccoon skunk beaver otter seal walrus bat turkey eagle owl peacock ostrich flamingo frog toad snake lizard crocodile alligator turtle tortoise snail spider bee butterfly ant insect worm", "animal", "a dog, a cat, a horse, a rabbit, an elephant or a giraffe"),
            ("fish shark whale dolphin octopus crab lobster jellyfish goldfish starfish shrimp", "sea animal", "a duck, a penguin, a boat or a pond"),
            ("unicorn alien ghost monster zombie witch wizard king queen prince princess pirate ninja clown vampire mermaid angel fairy superhero santa", "character", "a person, a robot, a snowman or a dinosaur"),
            ("digger bulldozer excavator forklift tank wagon trailer cart carriage submarine drone parachute kite raft canoe kayak ferry ship cruise hovercraft spaceship ufo sled sleigh rollerblades skates scooter", "vehicle", "a tractor, a truck, a train, a boat, a helicopter or a rocket"),
            ("shirt shirts pants trousers shorts jacket coat dress skirt sock socks shoe shoes boot boots glove gloves scarf hat cap helmet belt tie suit purse handbag wallet backpack bag bags basket necklace bracelet watch earring crown", "thing to wear or carry", "a suitcase, a bucket or a wardrobe"),
            ("hammer nail nails screw screws screwdriver drill saw axe shovel spade rake hoe hose pliers wrench toolbox rope chain bolt broom mop vacuum duster iron", "tool", "a ladder, a wheelbarrow or a bucket"),
            ("fork forks knife knives spoon spoons pan pans pot pots kettle toaster blender mixer napkin napkins tablecloth tray jug teapot jar bowl bowls lid", "kitchen thing", "a plate, a cup, a bottle, a stove or a microwave"),
            ("bread cheese burger burgers sandwich cookie cookies donut donuts candy chocolate icecream soup salad pasta rice egg eggs meat steak chicken nuggets sausage banana bananas grape grapes cherry cherries strawberry lemon pear peach melon watermelon pineapple carrot carrots tomato tomatoes potato potatoes onion corn lettuce pepper coffee tea juice milk water wine beer soda", "food or drink", "a cake, a pizza, an apple, a pumpkin, a cup or a bottle"),
            ("soap shampoo toothbrush toothpaste faucet tap shower mattress blanket curtain curtains duvet sheet sheets carpet radiator heater fan chandelier hanger iron", "household thing", "a towel, a pillow, a rug, a bed or a bathtub"),
            ("phone telephone tablet camera microphone headphones keyboard router radio projector battery charger console calculator telescope microscope binoculars", "device", "a laptop, a tv, a speaker or a printer"),
            ("pen pens pencil pencils eraser ruler scissors glue tape stapler folder envelope letter letters newspaper magazine calendar notebook stamp map paper marker crayon", "stationery", "a book, a globe, a whiteboard or an easel"),
            ("violin drum drums trumpet flute harp cello saxophone banjo accordion", "instrument", "a piano or a guitar"),
            ("bat racket racquet net dumbbell dumbbells treadmill skis surfboard frisbee dart darts medal chess dice puzzle doll lego", "sport or toy", "a ball, a goal, a basketball hoop, a trampoline or a teddy bear"),
            ("island dune valley canyon ocean swamp meadow", "landform", "a pond, a rock, a tree or a beach"),
            ("leaf leaves branch tulip daisy moss vine weed", "plant", "a flower bed, a bush, a mushroom or a tree"),
            ("theater theatre cinema bank airport harbor harbour dock pier palace cathedral tomb tunnel gym garage mall prison jail museum library police observatory dam colosseum", "building", "a house, a building, a shop, a school, a castle or a mosque"),
            ("sandcastle seashell shell shells starfish", "beach toy", "a bucket, a towel, an umbrella, a rock or a castle"),
            ("moon planet star stars comet satellite astronaut", "thing in the sky", "a rocket, a robot or a globe"),
            ("roundabout highway motorway overpass flyover exit parking", "piece of road", "a street, a crossroad, a bridge or a parking lot"),
            ("roof window windows chimney balcony porch elevator lift escalator ceiling floor basement attic", "part of a building", "a door, a wall, stairs, or a building with more floors")
        };

        static readonly Dictionary<string, int> Index = Build();
        static Dictionary<string, int> Build()
        {
            var d = new Dictionary<string, int>();
            for (int i = 0; i < Families.Length; i++) foreach (var w in Families[i].Words.Split(' ')) if (!d.ContainsKey(w)) d[w] = i;
            return d;
        }

        /// <summary>A real word, so not a spelling mistake.</summary>
        public static bool Known(string word) => Index.ContainsKey(word) || word.EndsWith("s") && Index.ContainsKey(word.Substring(0, word.Length - 1));

        /// <summary>"I don't have a lion, but I can add a dog, a cat, ..." or null for words that mean nothing to it.</summary>
        public static string Offer(string word)
        {
            if (!Index.TryGetValue(word, out int i) && !(word.EndsWith("s") && Index.TryGetValue(word.Substring(0, word.Length - 1), out i))) return null;
            bool many = word.EndsWith("s") && !word.EndsWith("ss") || new[] { "bread", "cheese", "candy", "chocolate", "soup", "salad", "pasta", "rice", "meat", "corn", "lettuce", "coffee", "tea", "juice", "milk", "water", "wine", "beer", "soda", "soap", "shampoo", "toothpaste", "glue", "tape", "paper", "moss", "chess", "lego", "stationery" }.Contains(word);
            return $"I don't have {(many ? "any " : "aeiou".IndexOf(word[0]) >= 0 && !word.StartsWith("uni") && !word.StartsWith("uk") ? "an " : "a ")}{word}, but I can add {Families[i].Offer}.";
        }
    }
}
