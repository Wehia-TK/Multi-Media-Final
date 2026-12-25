"""Lets the local language model write new phrasings of 18 goals for Program.cs.

Usage: python write_sentences.py a|b|c output.json      (Ollama must be running with qwen3.5:4b)
Only counts are printed, so that nobody reads the sentences before they are measured.
"""
import json, os, re, sys, urllib.request

SPEAKERS = {
    "a": (1000, ["a ten-year-old child", "a busy interior designer", "someone who speaks English as a second language", "a chatty grandparent"]),
    "b": (5000, ["a teenager in a hurry", "a retired engineer", "a primary school teacher", "a film director on set"]),
    "c": (9000, ["an impatient gamer", "a museum guide", "a foreign exchange student", "a carpenter"]),
}
GOALS = {
    "surround": "get several more chairs placed at the table (at least three)",
    "flip": "turn the table upside down",
    "tip": "tip the lamp over so it lies on its side",
    "addplant": "add one plant next to the sofa",
    "color": "make the sofa red",
    "bigger": "make the lamp bigger",
    "smaller": "make the sofa smaller",
    "delete": "remove the chair",
    "moveleft": "move the sofa to the left",
    "swap": "let the table and the sofa trade places",
    "stack": "build a stack of three cubes",
    "replace": "put a vase where the lamp is, instead of the lamp",
    "corner": "add one plant in a corner",
    "clear": "remove everything from the scene",
    "face": "turn the chair so it faces the sofa",
    "book": "add one book lying on the table",
    "dup": "make one copy of the chair",
    "livingroom": "build a complete living room",
}

seed, who = SPEAKERS[sys.argv[1]]
benchmark = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/SceneSpeak/Core/Benchmark.cs")
plain = lambda s: re.sub(r"[^a-z0-9 ]", "", s.lower()).strip()
seen = {plain(s) for s in re.findall(r'"((?:[^"\\]|\\.)*)"', open(benchmark, encoding="utf8").read())}  # nothing the benchmark already has
out = {}
for i, (goal, text) in enumerate(GOALS.items()):
    got = []
    for attempt in range(3):
        prompt = ("A 3D scene editor is controlled by speaking to it. The scene has a table with a lamp on it, a blue chair to the left of the table and a sofa to the right of the table. "
                  f"The user wants to: {text}. Write what four different people would naturally say to the editor for exactly this, one sentence each: " + "; ".join(who) +
                  ". Name the objects, change nothing else, and keep each under 16 words. Answer with a JSON array of four strings.")
        body = {"model": "qwen3.5:4b", "stream": False, "think": False, "messages": [{"role": "user", "content": prompt}],
                "format": {"type": "array", "items": {"type": "string"}, "minItems": 4, "maxItems": 4},
                "options": {"temperature": 0.9, "seed": seed + i * 10 + attempt, "num_predict": 220}}
        request = urllib.request.Request("http://localhost:11434/api/chat", json.dumps(body).encode(), {"Content-Type": "application/json"})
        try:
            answer = json.loads(json.load(urllib.request.urlopen(request, timeout=90))["message"]["content"])
        except Exception as e:
            print(goal, "error", type(e).__name__); continue
        for s in answer:
            s = re.sub(r"\s+", " ", s).strip()
            if plain(s) and plain(s) not in seen and len(got) < 4: got.append(s); seen.add(plain(s))
        if len(got) == 4: break
    out[goal] = got
json.dump(out, open(sys.argv[2], "w", encoding="utf8"), indent=1)
print("sentences:", sum(map(len, out.values())))
