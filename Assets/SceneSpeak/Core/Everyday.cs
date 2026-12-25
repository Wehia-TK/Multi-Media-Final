using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SceneSpeak.Core
{
    /// <summary>
    /// Turns the roundabout ways people say things into the plain wording the parser knows: "a dog walking on the
    /// pavement" is a dog on the pavement, "in the front yard" is in front of the house. Nothing here decides
    /// what to do, so every rule can be read, and tested, as one sentence becoming another.
    /// </summary>
    public static partial class Everyday
    {
        const RegexOptions How = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        const string Doing = "walking|standing|playing|waiting|running|sleeping|napping|grazing|strolling|jogging|relaxing|resting|hanging out|driving|eating|talking|chatting|reading|shopping|swimming|fishing|crossing|stopped|placed|positioned|located|situated";
        const string Verbs = "make|move|turn|put|set|change|add|remove|delete|shrink|enlarge|rotate|swap|replace|bring|take|push|pull|paint|colou?r|spread|give|get|clear|lower|raise|let";

        static readonly (Regex from, string to)[] Rules =
        {
            // Talking to the program: "oh dear, ...", "hey editor, ...", "my dear, could you ..."
            R("[\"\u201c\u201d]+", ""), R(@"[\s,;:]+$", ""), R(@"^\s*[a-z]+\s*:\s+(?=\w)", ""),
            // Why someone wants it doesn't matter: "for this shot", "so I can see it"
            R(@",? for (?:this|the|our|my|that|his|her|their) (?:next |first |last |final |big |little )?(?:shot|scene|story|film|movie|video|photo|picture|play|show|presentation|project|set|lesson|class|kids|children|guests|party|take|close ?up)\s*[.!?]*$", ""),
            R(@",? so (?:that )?(?:i|we|you|people|everyone|everybody|the (?:kids|children|guests|students|audience|actors?)|my \w+)(?:'ll|'m|'re)? (?:can|could|may|might|will|don'?t|won'?t|have|get|able)\b.*$", ""), R(@",? because .+$", ""),
            R(@"^\W*(?:(?:oh|ah|aw|my|hello|hey|hi|well|gosh|goodness|um|uh|okay|ok|alright|now|so|please)\b[\s,!.]*)*(?:dear|dearie|deary|sweetie|sweetheart|darling|honey|buddy|pal|mate|computer(?=\s*,)|editor|assistant|scene ?speak|my friend)\b(?: me)?[\s,!.:]*", ""),
            R(@"^\W*(?:(?:oh|ah|aw|gosh|goodness|wow|hmm+|um+|uh+|er)\b[\s,!.]+)+(?=\w)", ""), R(@",? (?:my )?(?:dear|dearie|sweetie|darling|honey)\b(?=\s*[,.!?]|\s*$)", ""),
            R(@"^\s*(?:please )?(?:can|could|would|will) (?:someone|somebody|anyone|we all|you all|you guys) (?:please )?", ""),
            R(@"^\s*(?:please )?(?:help me|let me|let us) (?:to )?(?=\w)", ""), R(@"^\s*(?:we|you|i) (?:need|want|have|ought|would like|'d like|'d love|would love|wish|plan) to (?=\w)", ""), R(@"^\s*(?:we|i)(?:'d| would) (?:like|love) to (?=\w)", ""),
            R(@"\b(?:let'?s |let us )?get rid of\b", "delete"),
            R(@"\b(?:at least|at the very least|a minimum of|no fewer than|no less than|at most|a total of) (?=(?:a|an|one|two|three|four|five|six|seven|eight|nine|ten|\d+)\b)", ""),
            R(@"\b(a|one|an) single (?!bed)", "one "),
            // Everything goes: "remove every object including the table"
            R(@"^\s*(?:please )?(?:remove|delete|clear|erase|take away|throw out|wipe) (?:out )?(?:every ?thing|every (?:single )?(?:object|item|thing|piece)|all (?:of )?(?:the )?(?:objects|items|things|stuff|furniture))[, ]+including\b.*$", "clear the scene"),
            R(@"^(\s*(?:please )?(?:delete|remove|take away|erase) .+?) with (the|its|that) (\w+)(?=\s*,)", "$1 and the $3"),
            R(@"^\s*(?:please )?(?:remove|delete|clear|take|get|wipe|sweep) (?:every ?thing|all (?:of )?(?:the )?(?:things|objects|items|stuff)|it all) (?:that is |that's |which is )?(?:from|off|off of|on|on top of) ((?:the|that|this|my) (?!scene|room|world|ground|floor|map)\w+)\W*$", "clear $1"),
            R(@"^\s*(?:please )?(move|push|slide|shift|scoot|pull) ((?:the|that|this|my) .+?|it|them) (?:(?:off |over )?to (?:the|one) side|sideways|aside)\W*$", "$1 $2 to the right"),
            // Lying on its side
            R(@"^\s*(?:please )?(?:rotate|turn|tilt|tip|lay|put|knock|make|push|flip|set|place|get|move|drop|roll) (?:the|that|this|my) ((?!(?:down|over|up|around|ninety|so|by|on|onto|to|until|and|then|lying|laying|lies|lie|lay|that|it|completely|flat|sideways|gently|\d+)\b)\w+(?: (?!(?:down|over|up|around|ninety|so|by|on|onto|to|until|and|then|lying|laying|lies|lie|lay|that|it|completely|flat|sideways|gently|\d+)\b)\w+)?)\b(?: (?!and\b|then\b)[\w']+,?)*? (?:(?:on|onto) (?:its|his|her) side|(?:lying|laying|lies|lie|lay) (?:down |over )?sideways)\W*$", "tip the $1 on its side"),
            R(@"^\s*(?:the )?(?!(?:please|now|then|ok|okay|hey|yes|no|just|and|also|well|sure|next)\b)(\w+),\s*(?:please )?(?:tilt|tip|lie|lay|fall|roll|topple)(?: over| down)?(?: (?:to|and) (?:lie|rest|lay))?(?: on its side| sideways| flat| over| down)?\W*$", "tip the $1 on its side"),
            // Facing something
            R(@"^\s*(?:please )?(?:rotate|turn|spin|swivel|angle|point|orient|make|have|get|move|position|adjust) ((?:the|that|this|my) \w+(?: (?!(?:left|right|around|over|so|to|until|till|and)\b)\w+)?)(?: around| over| left| right| a bit| a little| slightly| (?:\d+|ninety|forty five|a hundred and eighty) degrees)*,? (?:(?:so (?:that )?|until |till )(?:it|he|she|they)(?: is| are|'s|'re)? |to |and (?:make it )?)?(?:be )?(?:fac(?:e|es|ing)(?: towards?| to)?|look(?:s|ing)? (?:at|towards?)|point(?:s|ing)? (?:at|to|towards?)) ((?:the|that|this|my) \w+(?: \w+)?)\s*(?:now|instead|please|directly)?\s*[.!?]?$", "make $1 face $2"),
            R(@",? so (?:that )?(?:it|they|he|she) (?:all )?(?:faces?|looks? (?:at|towards?)|points? (?:at|to|towards?)|(?:is|are) facing) (?=(?:the|that|this|my|each other)\b)", " facing "),
            // Changing places
            R(@"^\s*(?:please )?(?:(?:i|we) (?:need|want|would like|'d like)|i'd like|we'd like|make|have|let|get|can|could|should)? ?((?:the|that|this|my) .+?) and ((?:the|that|this|my) .+?) (?:to |should |must |can )?(?:switch|swap|trade|change|exchange|reverse) (?:their |with )?(?:places|positions|spots|locations|sides|seats)\W*$", "swap $1 and $2"),
            R(@"^\s*(?:please )?(?:switch|swap|trade|exchange) (?:the )?(?:places|positions|spots|locations|sides) (?:of|between|for) ", "swap "),
            // In place of something
            R(@"^\s*(?:please )?(?:put|place|set|add|leave) (an? (?:\w+ ){0,2}?\w+) where ((?:the|that|this|my) .+?) (?:is|was|stands|sits|used to be|stood)(?: (?:on|under|next to|beside|near|by) (?:the|that|this|my) \w+)?(?: now| right now| standing| sitting)?\W*$", "replace $2 with $1"),
            R(@"^\s*(?:please )?(?:take|remove|delete|throw) (?:away |out )?((?:the|that|this|my) (?:\w+ )?\w+?)(?: away| out| off| from there)?,? (?:and |then |and then )(?:put|place|set|add|leave) (an? (?:\w+ ){0,2}?\w+) (?:there|here|in (?:its|the same|that) (?:place|spot|position)|instead|where it was)\W*$", "replace $1 with $2"),
            R(@"^\s*(?:please )?(?:swap|switch|replace|exchange|change|trade)(?: out)? ((?:the|that|this|my) .+?) (?:with|for|by) (an? (?:\w+ )?\w+) (?:on|on top of) ((?:the|that|this|my) \w+)\s*[.!]?$", "replace $1 on $3 with $2"),
            // Corners of the room
            R(@"\b(?:in|into|over in) (?:(?:a|an|any|some|one|that|this)(?: (?:empty|free|spare|nice|quiet|cozy|cosy|open|far))? corner|one of the corners|the (?:empty|free|spare) corner)\b(?! of (?!the (?:room|scene)))", "in the corner"),
            // Stacks
            R(@"\b(?:an? )?(?:little |small |tall |nice )?(two|three|four|five|six|seven|eight|\d)[- ](cube|box|crate|block|book|brick|barrel)s?[- ](?:high )?(?:stack|tower|pile)\b", "a stack of $1 $2"), R(@"\ba (?:little |small |tall |nice |neat )*(?:tower|pile) of (?=(?:two|three|four|five|six|seven|eight|\d+) )", "a stack of "),
            R(@"\b((?:two|three|four|five|six|seven|eight|\d) (?:\w+ )?(?:cubes|boxes|crates|blocks|books|bricks|barrels)),? (?:all )?(?:(?:stacked|piled)(?: up| high)?(?: on top of (?:each other|one another))?|(?:(?:standing|placed|put|sitting|set) )?(?:one on top of (?:each other|one another|another|the other)|on top of (?:each other|one another)))\b", "a stack of $1"),
            R(@"\b(stack|tower|pile) (?:consisting|made(?: up)?|composed|built|formed)(?: out)? (?:of|from)\b", "$1 of"), R(@"\b(stack|tower|pile) of (?:exactly|precisely|just|only) ", "$1 of "),
            // One more of the same
            R(@"^\s*(?:please )?(?:i|we)? ?(?:need|want|require|make|create|give me|add|get me|get|have|put)(?: me)? (?:a|an|one|another|one more|an exact)(?: exact| second| identical)? (?:duplicate|copy|clone|replica|twin|instance|version) of (?:the|that|this|my) ", "duplicate the "),
            // Taking things out
            R(@"^\s*(?:please )?(?:just )?(?:cut out|take off|take out|get out|scrap|ditch|toss out|toss(?! [^,;.]*\b(?:on|onto|in|into|over|at|to|next to|beside|under|near|behind)\b)|lose|strip out|strike) (?=(?:the|that|this|those|these|my) )", "delete "),
            // "a vase instead of the lamp"
            R(@"^\s*(?:please )?(?:(?:i|we) (?:want|need|would like|'d like|prefer|'d prefer)|i'd like|i'd prefer|i'd rather have|put|place|add|give me|use|have|get) (an? (?:\w+ )?\w+) (?:instead of|in place of|rather than) ((?:the|that|this|my) (?:\w+ )?\w+?)(?: there| here| please)?\s*[.!]?$", "replace $2 with $1"),
            R(@"\b(an? (?:\w+ )?\w+) to (?:lie|sit|stand|rest|hang|go|be) (?=(?:on|in|under|next to|beside|behind|in front of|near|by|between|on top of)\b)", "$1 "),
            R(@"\b(put|place|set|add) (.+?) down (?=(?:by|near|next to|beside|on|in|behind|under) (?:the|that|this|my|a)\b)", "$1 $2 "),
            R(@"^\s*(?:please )?(?:make|add|create|get|give me|put|i want|i need|have)(?: me)? (?:another|one more|a second)(?: one| copy)? (?:of|like|just like) (?:the|that|this|my) ", "duplicate the "),
            // Chairs belong around a table
            R(@"\b((?:chairs|stools|seats)) (?:sitting |placed |set |standing )?(?:to|at) (?:the|that|this|my) ((?:\w+ )?(?:table|desk))\b", "$1 around the $2"),
            R(@"(?<=\b(?:add|put|get|place|bring|want|need|have) .+) to (?:finish|complete|fill|decorate|furnish|brighten|make|liven|cozy|go in)(?: up| out)? (?:the |this |my |our )?(?:(?:living|dining|sitting) )?(?:room|space|scene|place|area)(?: (?:complete|cozy|cosy|nicer|nice|perfect|(?:feel|look) \w+(?: \w+)?|more \w+))?\s*[.!]?$", ""),
            R(@"^\s*(?:i|we) (?:want|need|would like|'d like|'d love) ((?:the|that|this|my) .+?) (?:to be |painted |in |colou?red )?(red|blue|green|yellow|orange|purple|pink|white|black|brown|gr[ae]y|beige|gold|silver)\s*[.!]?$", "make $1 $2"),
            R(@"\b(?:that is |that's |which is |that )?(?:sitting|sits|standing|stands) (?=(?:on|under|next to|beside|behind|near|by|in front of) (?:the|that|this|my) )", ""),
            // "the table is too small, make it bigger": "it" is the table, whatever was added last.
            R(@"^\s*((?:the|that|this|those|these|my) (?!(?:room|sky|scene|weather|world|place|lighting|light|sun|day|night|view|ground|floor|city|town|park|whole|rest)\b)\w+(?: \w+)?) (?:is|are|looks?|seems?|feels?) (?:still |way |far |a bit |a little |much |kind of )*(?:in the (?:way|wrong place|wrong spot|road)|(?:too |so |very |really |pretty )*\w+(?: here| there| now)?)[\s,.;:]+(?:so |then |and |please |can you |could you |lets |let'?s )*(make|move|turn|put|change|remove|delete|shrink|enlarge|rotate|replace|bring|take|push|pull|paint|colou?r|lower|raise) (?:it|them)\b", "$2 $1"),
            R(@"^\s*(?:it'?s|it is|the (?:room|scene|place|world|city|park) is) (?:way |far |a bit |a little |much )*(?:too|so|very|really|pretty) dark(?: here| in here| now)?[\s,.;:]*(?:so |please |can you )*make (?:it|everything|the room|the scene) (?:much |a bit |a little )?(?:brighter|lighter|bright)\s*[.!]?$", "make it noon"),
            R(@"^\s*(?:it'?s|it is|the (?:room|scene|place|world|city|park) is) (?:way |far |a bit |a little |much )*(?:too|so|very|really|pretty) (?:bright|light)(?: here| in here| now)?[\s,.;:]*(?:so |please |can you )*make (?:it|everything|the room|the scene) (?:much |a bit |a little )?(?:darker|dimmer|dark)\s*[.!]?$", "make it evening"),
            // "it's too bright, make it evening": the reason adds nothing.
            R(@"^\s*(?:it'?s|it is|it looks|it feels|this is|that'?s|that is|they'?re|they are|the \w+(?: \w+)? (?:is|are|looks?)) (?:still |way |far |a bit |a little |much |kind of )*(?:too|so|very|really|pretty) \w+(?: here| there| now)?[\s,.;:]*(?:so |then |please |can you |could you |lets |let'?s )*(?=(?:" + Verbs + @")\b)", ""),
            R(@",\s*(?=(?:each|all|both)(?: of them| of which| one)? (?:with|having)\b)", " "),
            R(@"(?<=\s)'?em\b", "them"),
            R(@"(?<=\w )(?:" + Doing + @") (?:around|about|together)\s*[.!]?$", ""),
            // "i don't like the chairs, remove them"
            R(@"^\s*i (?:don'?t|do not) (?:really )?(?:like|want|need) (.+?)[\s,.;:]+(?:so |then |please |can you |could you )*(?:remove|delete|get rid of|take away|take) (?:it|them|that|those)(?: out| away| off)?\s*[.!]?$", "remove $1"),
            R(@"^\s*i (?:don'?t|do not) (?:really )?(?:like|want|need) ((?:the|this|that|these|those) .+?)(?: any ?more| anymore)?\s*[.!]?$", "remove $1"),
            R(@"^\s*(?:please )?bring (?:it|them|that|those|him|her) back\s*[.!]?$", "undo"),
            R(@"^\s*(?:ok |well |hmm |no )*(?:that'?s|it'?s|its|that is|it is|this is|they'?re|they are) (?:still |way |a bit |a little |far |much )*too (?:big|large|huge|tall|wide|high|long)\s*[.!]?$", "make it smaller"),
            R(@"^\s*(?:ok |well |hmm |no )*(?:that'?s|it'?s|its|that is|it is|this is|they'?re|they are) (?:still |way |a bit |a little |far |much )*too (?:small|tiny|little|short|low|narrow)\s*[.!]?$", "make it bigger"),
            R(@"^\s*(?:ok |well |hmm |no )*(?:it'?s|its|it is) (?:still |way |a bit |a little |far |much )*too dark(?: here| now)?\s*[.!]?$", "make it day"),
            R(@"^\s*(?:ok |well |hmm |no )*(?:it'?s|its|it is) (?:still |way |a bit |a little |far |much )*too bright(?: here| now)?\s*[.!]?$", "make it evening"),
            R(@"\b(another|an?|the other) (\w+) but (?:in |a |with )?(\w+)(?: one)?\b", "$1 $3 $2"),
            R(@"\bthe (first|second|third|fourth|last) and (?:the )?(first|second|third|fourth|fifth|last) (\w+?)s?\b(?! \w*s\b)", "the $1 $3 and the $2 $3"),
            R(@"\b(?:make|have|let|get) (the .+?|them|all .+?|everyone) (?:to )?(?:stand|walk|sit|wait|line up|be)? ?in a (line|row|circle)\b", "arrange $1 in a $2"),
            R(@"^\s*(?:put|place|keep) (each|every)(?: of the| one of the)? (.+?) (?:inside|in|into|behind) (?:its|their|his|her) own (fence|wall|pen|enclosure|cage)s?\s*[.!]?$", "add a fence around $1 $2"),
            R(@"^\s*(?:give|let) (.+?) (?:all )?(?:have )?(different|varying|various|random|varied) (heights|sizes|floors|numbers of floors)\b", "make $1 $2 $3"),
            R(@"^(\s*make .+?) (?:all )?(?:have|be|of|with) (different|varying|various|random|varied) (heights|sizes|floors|numbers of floors)\b", "$1 $2 $3"),
            R(@"\bthe first and (?:the )?last\s*[.!]?$", "the first and the last"),
            R(@"(?<=\w )playing (?:football|soccer|basketball|tennis|volleyball|cards|games|catch|chess|golf|music|cricket)\b", ""),
            R(@"\b(them|these|those) all\b(?! of)", "$1"),
            R(@"\bthe rest of (?:the |them\b)?", "the other "), R(@"\bthe (?:rest|remaining ones|remainder|originals|original ones)\b", "the others"),
            R(@"\b(?:make|build|form|create) an? (?:tower|stack|pile) (?:out of|from|with|using) (them|these|those|the \w+|all the \w+)\s*[.!]?$", "stack $1"),
            R(@"\b(?:make|build|form|create) an? (line|row|circle|ring|grid) (?:out of|from|with|using) (them|these|those|the \w+|all the \w+)\s*[.!]?$", "arrange $2 in a $1"),
            R(@"\b(make|have) (.+?) match (?:the (?:colou?r )?(?:of )?)(?:the )?(\w+)(?:'s colou?r)?\b", "$1 $2 the same color as the $3"),
            R(@"\b(?:tuck|push) (?:the |all the |all |in the )?chairs in(?: again)?(?: under the table| to the table)?\s*[.!]?$", "move the chairs around the table"),
            R(@"\b(put|place|move|set|bring) (.+?) back (?=(?:on|onto|in|into|under|next to|beside|against|inside|behind) (?:the|a|its|my|to)\b)", "$1 $2 "),
            R(@"\b(night|night ?time|dark|evening) (?:with|and) (?:the |lots of |many |some |a )?(?:full )?(?:stars|starry sky|moon|moonlight)\b", "$1"), R(@"\b(?:a )?(?:starry|moonlit) night\b", "night"),
            R(@"^\s*(?:please )?make (?:it|the (?:lighting|lights|light|mood|scene|room|place|atmosphere)) (?:a bit |a little |more |look |feel |all )*(?:romantic|cozy|cosy|moody|spooky|scary|intimate|mysterious)\s*[.!]?$", "make it night and turn on the lights"),
            R(@"\b(on the (?:\w+ )?(?:road|street|railway|tracks?)),? one (?:behind|after) (?:the other|another)\b", "$1"), R(@",? one (?:behind|after) (?:the other|another)\b", " in a column"),
            R(@"\blight (?=(?:the|all the|a|both|every|each) (?:\w+ )?(?:candles?|lamps?)\b)", "turn on "),
            R(@"\b(\d+)[- ]?(?:meters?|metres?|m)[- ]long (road|street|path|walkway|fence|wall|railway|avenue|highway|sidewalk|hedge|track|river)\b", "$2 $1 meters long"),
            R(@"\b(road|street|path|walkway|fence|wall|railway|avenue|highway|sidewalk|hedge|track|river)(?: that is| that's| which is|,)? (?:with a length of |of )?(\d+) ?(?:meters?|metres?|m)(?: long| in length)?(?= |$|[.,!])(?! (?:to|from|behind|in|left|right|away|wide|apart|high|tall))", "$1 $2 meters long"),
            R(@"^(\s*(?:add|put|place|build|create) .*?\b(?:buildings|towers|skyscrapers|houses|trees)\b)( .+?),? (?:with|of|in|at) (different|varying|various|random) (heights|sizes|floors)\s*[.!]?$", "$1 with $3 $4$2"),
            R(@"^\s*(?:please )?(rotate|turn|spin|twist) (.+?),? (?:slightly|just a little|just a bit|a little bit|a little|a bit|a tad|a touch)\s*[.!]?$", "$1 $2 15 degrees"), R(@"^\s*(?:please )?slightly (rotate|turn|spin|twist) (.+?)\s*[.!]?$", "$1 $2 15 degrees"),
            R(@"\b(?:make|have) (.+?) (?:chase|follow|run after|go after) (the \w+(?: \w+)?|it|me)\s*[.!]?$", "move $1 behind $2 and make it face $2"),
            R(@"\bagainst the (?:back|far|rear) wall\b", "against the wall"),
            R(@"\b(painting|picture|poster|mirror) (?:above|over) (?=the |my |a )", "$1 behind "),
            R(@"^\s*(?:please )?(?:make|let) (?:it|the (?:scene|world|town|city|place)) (?:look |feel |be )?(?:like )?(?:it'?s )?(?:autumn|fall|autumnal)\s*[.!]?$", "paint all the trees orange"),
            R(@"^\s*(?:please )?(?:make|let) (?:it|the (?:scene|world|town|city|place)) (?:look |feel |be )?(?:like )?(?:it'?s )?winter\s*[.!]?$", "make it snow"), R(@"^\s*(?:please )?(?:make|let) (?:it|the (?:scene|world|town|city|place)) (?:look |feel |be )?(?:like )?(?:it'?s )?(?:summer|spring)\s*[.!]?$", "make it sunny"),
            R(@"\b(?:a bit|a little|a little bit|slightly|a tad|a touch|much|way|even|a lot) (darker|lighter|paler)\b", "$1"),
            R(@"\b(?:near|close to|around|by|towards?) the (?:middle|cent(?:er|re))\b(?: of (?:the |it\b)?(?:town|city|village|park|farm|scene|room)?)?", "in the middle"),
            R(@"\b(?:make|do) that (?=(?:a|an|one|two|three|four|five|six|seven|eight|nine|ten|\d+) )", "make it "),
            R(@"^(.*?\b(?:road|street|avenue|path|walkway|railway|river))(?: with|,)? (?:(?:that )?(?:has|having) )?((?:\w+ ){1,3})on one side(?: of (?:it|the (?:road|street)))?(?:,| and)? (?:and )?((?:\w+ ){1,3})on the other(?: side| one)?(?: of (?:it|the (?:road|street)))?\s*[.!]?$", "$1 and put $2on the left side of the street and put $3on the right side of the street"),
            R(@"^(\s*(?:put|add|place|build) (?:\w+ ){1,3})on one side of (?:it|the (?:road|street))(?:,| and)? (?:and )?((?:\w+ ){1,3})on the other(?: side| one)?(?: of (?:it|the (?:road|street)))?\s*[.!]?$", "$1on the left side of the street and put $2on the right side of the street"),
            R(@"\b(?:driving |going |heading )?in opposite directions?\b", ""),
            R(@"^\s*(?:please )?(?:push|pull|move|bring|slide) (?:the |all the )?(chairs|stools)(?: in)? closer(?: in)?(?: to the table)?\s*[.!]?$", "move the $1 around the table"),
            R(@"^\s*(?:please )?(?:have|let|get) ((?:a|an|some|two|three|four|five|six|\d+|a few) \w+) (?:play|playing|stand|standing|sit|sitting|walk|walking|wait|waiting|run|running|dance|dancing) (?=(?:in|on|at|next|near|by|under|around|behind|beside|along|across|between|inside)\b)", "add $1 "),
            R(@"^\s*(?:please )?line (?:both|the two|the|its) sides (?:of (the \w+(?: \w+)?|it|my \w+) )with (.+)$", "add $2 on both sides of $1"), R(@"^\s*(?:please )?line (?:both|the two|the|its) sides with (.+)$", "add $1 on both sides of the street"),
            R(@"\baround the (?:whole |entire )?(?:yard|property|lot|plot)\b", "around everything"), R(@"\b(?:along|at|in|on) the (?:back|rear|edge) of the (?:yard|garden|property|lot)\b", "behind the house"), R(@"\b(?:in|on) the yard\b", "in front of the house"),
            R(@"\b(in front of|next to|beside|near|by|at|to) the front door\b", "in front of the house"),
            R(@"^(\s*how many .+?) (?:left|remaining|now|in total|altogether|there now|are there now)\s*\??$", "$1"),
            R(@"^\s*(?:please )?(rotate|turn|spin) (?:the )?((?!(?:by|it|them|that|this|these|those|him|her|everything|all|left|right|around)\b)[a-z]+(?: (?!by\b)[a-z]+)?) (15|30|45|60|90|120|135|180|270|360)\s*[.!]?$", "$1 the $2 $3 degrees"),
            R(@"\b(?:that is |who is |who's )?(?:leaning|resting) (?:on|against|up against)\b", "next to"), R(@"\bthe teacher'?s desk\b", "the first desk"), R(@"\bin the (front|back) (wall|fence)\b", "in the $1 of the $2"),
            // Junctions
            R(@"\b(?:another|an?|one more|a second|a new) (?:\w+ )??(?:road|street|avenue) (?:that |which )?(?:cross(?:es|ing)?|intersect(?:s|ing)?|cut(?:s|ting)? (?:through|across)|go(?:es|ing) across|perpendicular to|across) (?:it|that one|(?:the|this|that) (?:\w+ )?(?:road|street|avenue)|(?=\s*[.!]?$))", "a crossroad in the middle of the road"),
            R(@"\ban? (?:intersection|junction|crossroads?|cross road) (?:in|on|at) (?:the )?(?:middle|center|centre) of\b", "a crossroad in the middle of"),
            R(@"\b(at|on|near|beside|next to|around|by) (the|this|that|each|every) (?:intersection|junction|cross ?roads?)\b", "$1 $2 crossroad"),
            R(@"\bof (the|this|that) (?:intersection|junction|cross ?roads?)\b", "of $1 crossroad"),
            R(@",?\s+(?:with )?one (?=(?:on|at|in) (?:each|every) corner\b)", " "),
            R(@"\b(?:going|driving|travell?ing|moving|headed|heading) (?:in|to) (?:both|opposite) (?:directions|ways)\b(?: (?:on|along|down) the (?:road|street))?", "on the road"),
            R(@"\b(?:waiting|about|trying|ready) to cross(?: the (?:road|street))?\b", "next to the street"),
            R(@"\b(?:on|at|by|along|near) the (?:shore|shoreline|lakeshore|lakeside|waterside|waterfront|water'?s edge|riverbank|bank)\b(?: of (?:the|that) \w+)?", "next to the pond"),
            R(@"\bbed ?(?:sheets|cover|covers|spread)\b", "bed"),
            R(@"\b(?:at|to) the end of the (?:row|line)\b", "to the right of the right one"),
            R(@"\b(?:some|a few|several|a lot of|lots of|a bunch of) (?:farm )?animals\b(?=.*)(?<=\b(?:add|put|place|want|need|with|and|spawn|create) (?:some|a few|several|a lot of|lots of|a bunch of) (?:farm )?animals)", "a cow, a horse, a sheep and a dog"),
            R(@"\b(?:some|a few|several|a lot of|lots of|a bunch of) (?:vehicles|traffic)\b(?<=\b(?:add|put|place|want|need|with|and|spawn|create) (?:some|a few|several|a lot of|lots of|a bunch of) (?:vehicles|traffic))", "a car, a taxi, a bus and a van"),
            // Gardens belong to houses.
            R(@"\b(?:in|into|on|to|at) (?:each|every|all(?: the| of the)?)(?: house'?s?'?)? (?:front ?yards?|front gardens?|front lawns?)\b(?: of (?:each|every|the|all the) \w+)?", "in front of each house"),
            R(@"\b(?:in|into|on|to|at) (?:the|their) (?:front ?yards|front gardens|front lawns)\b(?: of (?:the|all the) \w+)?", "in front of each house"),
            R(@"\b(?:in|into|on|to|at) (?:each|every|all(?: the| of the)?)(?: house'?s?'?)? (?:back ?yards?|back gardens?)\b(?: of (?:each|every|the|all the) \w+)?", "behind each house"),
            R(@"\b(?:in|into|on|to|at) (?:the|their) (?:back ?yards|back gardens)\b(?: of (?:the|all the) \w+)?", "behind each house"),
            R(@"\b(?:in|into|on|to|at) (?:the|its|my|our|his|her) (?:front ?yard|front garden|front lawn) of\b", "in front of"),
            R(@"\b(?:in|into|on|to|at) (?:the|its|my|our|his|her) (?:back ?yard|back garden) of\b", "behind"),
            R(@"\b(?:in|into|on|to|at) (?:the |my |our )?(house|building|school|barn|cabin|castle)(?:'s)? (?:front ?yard|front garden|front lawn)\b", "in front of the $1"),
            R(@"\b(?:in|into|on|to|at) (?:the |my |our )?(house|building|school|barn|cabin|castle)(?:'s)? (?:back ?yard|back garden)\b", "behind the $1"),
            R(@"\b(?:in|into|on|to|at) (?:the|its|my|our|his|her|a) (?:front ?yard|front garden|front lawn)\b", "in front of the house"),
            R(@"\b(?:in|into|on|to|at) (?:the|its|my|our|his|her|a) (?:back ?yard|back garden)\b", "behind the house"),
            // "a dog walking on the pavement", "three people waiting at the bus stop"
            R(@"(?<=\w )(?<!\b(?:start|stop|keep|go|begin|and|then|am|i'm|be|for|of|like|mode) )(?:" + Doing + @")(?: around| about| together)? (?=(?:on|in|at|near|by|next to|under|beside|behind|in front|outside|across|between|inside|along|down|around|to the|with|over)\b)", ""),
            R(@"(?<=\b(?:people|persons?|kids|children|child|kid|men|women|man|woman|boys?|girls?|students?|dogs?|cats?|cows?|horses?|sheep|birds?|ducks?|pedestrians|shoppers|workers) )(?:" + Doing + @")(?: around| about| together)?\s*[.!]?$", ""),
            // "walk down the street"
            R(@"^\s*(?:let'?s |let me |lets |i want to |i'd like to |now |can i |please )*(?:go for a |take a )?(?:walk|stroll|wander) (?:down|along|up|on|onto|across|over to) (?=(?:the|my|this|that) )", "walk to "),
            R(@"\b(?:make|turn|change|convert) ((?:the |all |this |that |my )?(?:the )?(?:main )?(?:roads?|streets?)(?: \d+)?) (?:in ?to |to |be )?(?:an? )?(?:dirt|gravel|earth) (?:paths?|roads?|tracks?|streets?)\b", "paint $1 brown"),
            R(@"\b(?:dirt|gravel|earth) (?:road|track|street)\b", "brown road"), R(@"\bdirt path\b", "brown path"),
            R(@"\b(?:everyone|everybody|all of the people|all of the persons)\b", "all the people"),
            // "put two cars on the road and make one a taxi"
            R(@"\b(make|turn|change|paint|colou?r) (one|1)(?: into)? (?=(?:an? |red|blue|green|yellow|white|black|orange|purple|pink|brown|gr[ae]y|bigger|smaller|taller|shorter|face)\b)", "$1 one of them "),
            R(@"\b(bigger|smaller|taller|shorter|longer|wider|larger|higher|closer)(?:[\s,]+(?:and )?\1\b)+", "much $1"),
            R(@"^\s*(?:an?|just an?|only an?)? ?(?:bit|little|tad|touch) (?:more|further)[.! ]*$", "again"),
        };

        static (Regex, string) R(string from, string to) => (new Regex(from, How), to);

        public static string Plain(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            foreach (var (from, to) in Rules) text = from.Replace(text, to);
            return text;
        }

        const string Homes = @"(?:house|home|cabin|cottage|building|tower|skyscraper|castle|barn|shop|store|school|church|hospital|villa|hut)s?";
        const string Part = @"(?:(?:a|an|the|some|lots of|many|two|three|four|\d+) )?(?:\w+ ){0,2}?(?:roofs?|windows?|chimneys?|balcon(?:y|ies)|porch(?:es)?|attic|basement|elevator|front door|shutters)";
        static readonly Regex Parts = new Regex($@"(\b{Homes}\b(?: \d+)?),? (?:with|that has|having|which has) ({Part}(?:(?:,| and|, and) {Part})*)\b", How);
        static readonly Regex Land = new Regex(@",? (?:up )?(?:(?:on|onto|on top of|at the top of) (?:a|an|the|top of a|top of the) (?:\w+ ){0,2}?(?:cliff|island)|in (?:a|an|the) (?:\w+ ){0,2}?(?:valley|canyon|meadow|countryside|swamp|open field|green field|empty field))\b", How);

        /// <summary>Leaves out what no scene here can have, a red roof or a hill, and says so. The rest of the sentence still counts.</summary>
        public static string Possible(string text, List<string> notes)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            text = Parts.Replace(text, m => { notes.Add($"I left out \"{m.Groups[2].Value}\": buildings can change colour, size and floors, but not single parts."); return m.Groups[1].Value; });
            return Land.Replace(text, m => { if (m.Index == 0) return m.Value; notes.Add($"I left out \"{m.Value.Trim(' ', ',')}\": the ground here is flat."); return ""; });
        }

        /// <summary>The sentence without one item of a list, "and a unicorn" for instance; null when the word isn't in a list.</summary>
        public static string Without(string text, string word)
        {
            const string some = @"(?:(?:a|an|some|the|one|two|three|four|five|six|\d+|a few|several|many|a couple of|a pair of|lots of) )?(?:(?!and\b|with\b|on\b|in\b|of\b)\w+ ){0,2}?"; var w = Regex.Escape(word);
            if (!Regex.IsMatch(text, @"^\W*(?:please |can you |now |then |and )*(?:add|put|place|build|create|make|i want|i need|give me|set up)\b", How)) return null;
            var cut = Regex.Replace(text, $@"(?:,? and|,? with|,) {some}{w}\b(?! (?:on|in|under|behind|next|beside))", "", How); if (cut != text) return cut;                 // "... and a unicorn"
            cut = Regex.Replace(text, $@"\b((?:add|put|place|build|create|make|want|need|give me|set up|with) ){some}{w}(?:,? and|,) ", "$1", How); return cut != text ? cut : null; // "a unicorn and ..."
        }

        static readonly Regex Hello = new Regex(@"^\W*(?:hello|hi|hey|hiya|howdy|yo|good (?:morning|afternoon|evening))(?: there| again| everyone)?\W*$", How);
        static readonly Regex Thanks = new Regex(@"^\W*(?:thanks|thank you|thx|cheers|ty)(?: a lot| so much| very much)?\W*$", How);

        static readonly Regex Fire = new Regex(@"^\W*(?:please )?(?:light|start|ignite|turn on) (?:the |a )?(?:camp ?|bon ?)?fire(?:place)?\W*$", How);

        static readonly (Regex when, string name)[] Views =
        {
            (new Regex(@"^\W*(?:please |can you |now )*(?:zoom in|get closer|move closer|come closer|closer|go closer|zoom in a bit|zoom in more)\W*$", How), "in"), (new Regex(@"^\W*(?:please |can you |now )*(?:zoom out|zoom back out|back up a bit|move the camera back|further away|zoom out a bit|zoom out more|step back)\W*$", How), "out"),
            (new Regex(@"^\W*(?:please |can you |now |let me )*(?:show me|show|see|view|look at|look|let me see|give me)? ?(?:it|the (?:whole )?(?:scene|city|town|village|world|room|park|farm|thing|house)|everything|this|that)? ?(?:a |the )?(?:from (?:above|the top|the sky|up high|overhead)|top view|top[- ]down(?: view)?|bird'?s?[- ]eye(?: view)?|aerial view|overhead view)\W*$", How), "above"),
            (new Regex(@"^\W*(?:please |can you |now |let me )*(?:show me|show|see|view|look at|let me see|zoom out to|recent(?:er|re)|reset)? ?(?:the whole (?:scene|thing|city|town|world)|everything|the (?:camera|view)|recent(?:er|re)|the entire scene|the full scene)(?: again)?\W*$", How), "all"),
            (new Regex(@"^\W*(?:please |can you |now |let me )*(?:show me|show|see|view|look at|look|let me see) (?:it |the scene |the (?:city|town|village|room|park|farm|house) |everything |this )?from the (front|back|left|right)(?: side)?\W*$", How), ""),
        };
        static readonly Regex Show = new Regex(@"^\W*(?:please |can you |now |let me )*(?:zoom in on|zoom in to|zoom to|zoom into|zoom on|focus on|focus the camera on|show me|let me see|look closer at|take a closer look at|point the camera at|move the camera to|get closer to) (?!how|what|all the (?:objects|commands|words)|the (?:list|guide|keywords|objects|commands)|a list|commands|objects|help)((?:the|my|that|this|it|them|all the|every|\w+ \d+)\b.*?)\W*$", How);

        /// <summary>"zoom in", "show me the city from above", "focus on the red car": where the camera should go. The name is null for anything else.</summary>
        public static (string name, string target) View(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return (null, "");
            foreach (var (when, name) in Views) { var m = when.Match(text); if (m.Success) return (name != "" ? name : m.Groups[1].Value.ToLowerInvariant(), ""); }
            var at = Show.Match(text); return at.Success ? ("at", at.Groups[1].Value) : (null, "");
        }

        /// <summary>An answer to small talk that asks for nothing, or null.</summary>
        public static string Reply(string text) => text == null ? null
            : Hello.IsMatch(text) ? "Hello! Say or type what to build, for example \"add a street with three houses\", or ask for a whole scene such as \"a park\". Press Guide for everything I know."
            : Fire.IsMatch(text) ? "Campfires and fireplaces are always lit. Say \"make it night\" to see the glow."
            : Thanks.IsMatch(text) ? "You're welcome. What should come next?" : null;
    }
}
