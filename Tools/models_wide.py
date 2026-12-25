"""The third set of SceneSpeak models: landscape, castles and legends, and more of the city. Loaded by build_models.py.
Same conventions: X right, Y up, the front faces -Z, sizes in metres, "Tint" takes the object's colour in the app.
"""
SHADES.update({"Rock": (.46, .43, .39), "Snow": (.93, .95, .97), "Lava": (1, .3, .05), "Fall": (.75, .88, .95), "Ice": (.7, .87, .94), "Grass": (.3, .45, .2), "Copper": (.35, .6, .5)})
from mathutils import noise as mnoise

def surface_mesh(vs, fs, slots, pick, m0="Rock", smooth=False):
    """A mesh from Unity coordinates; pick(face centre, up) returns the slot of each face."""
    me = bpy.data.meshes.new("s"); me.from_pydata([P(*v) for v in vs], [], fs); me.update(); o = bpy.data.objects.new("s", me); bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    for s in slots: me.materials.append(mat(s))
    for f in me.polygons: f.material_index = slots.index(pick(f.center.x * -1, f.center.z, -f.center.y, abs(f.normal.z))); f.use_smooth = smooth
    parts.append(o); return o

def fbm(x, y, z, n=5): return mnoise.fractal(Vector((x, y, z)), .9, 2.1, n)

def height(size, n, h, slots, pick, smooth=False):
    """A round piece of land: h(x, z) gives the height inside a disc of the given size."""
    vs = [(0, h(0, 0), 0)]; fs = []; rings, seg = n, n * 3
    for r in range(1, rings + 1):
        for k in range(seg):
            a = 2 * math.pi * k / seg; t = r / rings; x, z = math.cos(a) * t * size[0] / 2, math.sin(a) * t * size[1] / 2; vs.append((x, max(0, h(x, z)) if r < rings else 0, z))
    for k in range(seg): fs.append((0, 1 + k, 1 + (k + 1) % seg))
    for r in range(rings - 1):
        for k in range(seg): a, b = 1 + r * seg, 1 + (r + 1) * seg; fs.append((a + k, b + k, b + (k + 1) % seg, a + (k + 1) % seg))
    return surface_mesh(vs, fs, slots, pick, smooth=smooth)

def boulder(x, y, z, r, seed=0, flat=.8, m="Rock"): blob(x, y, z, r, m, .16, 2, seed, flat)

# ---- landscape ----

def mountain():
    def h(x, z):
        t = math.hypot(x / 20, z / 20); base = max(0, 1 - t) ** 1.25; ridge = 1 - abs(fbm(x * .07 + 3, z * .07, 1.5)); return 22 * base * (.55 + .55 * ridge) + 1.2 * fbm(x * .35, z * .35, 7) * min(1, base * 6)
    height((40, 40), 34, h, ["Rock", "Snow", "Grass"], lambda x, y, z, up: "Snow" if y > 12.5 + 2.5 * fbm(x * .2, z * .2, 2) and up > .42 else "Grass" if y < 3.2 + 2 * fbm(x * .15, z * .15, 5) and up > .55 else "Rock")
def hill():
    def h(x, z): r = math.hypot(x, z) + .8 * fbm(x * .12, z * .12, 1) * min(1, max(0, math.hypot(x, z) - 14.5) / 3); k = min(1, max(0, (25 - r) / 10.6)); return 6 * k * k * (3 - 2 * k)
    height((50, 50), 26, h, ["Grass"], lambda x, y, z, up: "Grass", True)
def volcano():
    def h(x, z):
        r = math.hypot(x, z); a = math.atan2(z, x); cone = 14 * max(0, 1 - r / 15) ** 1.35 / (1 - 3 / 15) ** 1.35; g = .5 * math.sin(a * 11 + r * .4) * min(1, r / 5) * max(0, 1 - r / 15); y = cone + g + .5 * fbm(x * .3, z * .3, 3)
        return y if r > 3 else min(y, 14 - (3 - r) * 1.1)
    height((30, 30), 36, h, ["Rock", "Dark", "Lava"], lambda x, y, z, up: "Lava" if math.hypot(x, z) < 1.9 or abs(math.sin(math.atan2(z, x) * 2.5 + .6 + math.sin(math.hypot(x, z) * .7) * .35)) < .055 and 2.4 < math.hypot(x, z) < 11 else "Dark" if y > 7 else "Rock")
def waterfall():
    rnd = random.Random(4)
    for k in range(46):
        a = rnd.uniform(0, 1); x = rnd.uniform(-5.6, 5.6); z = rnd.uniform(.6, 4.2); top = 8.2 - abs(x) * .42 - (4.2 - z) * .5
        if abs(x) < 1.9 and z < 1.6: continue
        y = rnd.uniform(0, max(.5, top)); boulder(x, y, z, rnd.uniform(.9, 1.9), k, .85)
    for k in range(14): a = k * math.pi / 13; boulder(5.1 * math.cos(a), .1, -.6 - 3.6 * math.sin(a), rnd.uniform(.5, .95), 60 + k, .7)
    box(0, 0, 2.6, 8.6, 6.8, 3, "Rock", .4); box(0, 6.3, 2.2, 3.4, .9, 3.2, "Rock", .3)
    vs, fs = [], []; path = [(7.35, 3.2), (7.4, 1.6), (7.25, .9), (6.7, .45), (5.5, .15), (3.6, -.1), (1.8, -.25), (.35, -.35)]
    for j, (y, z) in enumerate(path):
        for i in range(13): t = i / 12 * 2 - 1; vs.append((t * (1.45 + .3 * j / 7), y - .12 * t * t, z + .1 * math.sin(i * 1.9) * (j > 2)))
    for j in range(len(path) - 1):
        for i in range(12): a = j * 13 + i; fs.append((a, a + 1, a + 14, a + 13))
    surface_mesh(vs, fs, ["Fall"], lambda *a: "Fall", smooth=True)
    for x, z, y in ((-4, 1.5, 6.3), (3.9, 1.7, 6.6), (-2.6, 3.2, 7.6), (2.9, 3.4, 7.4)): blob(x, y + .4, z, .8, "Leaf", .3, 2, int(x * 9), .8)
def cave():
    rnd = random.Random(9)
    for k in range(30):
        a = math.pi * k / 29; r = rnd.uniform(2.6, 3.0); boulder(r * math.cos(a) * 1.05, max(.3, 3.1 * math.sin(a)), -1.9 + rnd.uniform(-.3, .3), rnd.uniform(.75, 1.05), k)
    for k in range(34): a = rnd.uniform(0, math.pi); z = rnd.uniform(-1, 2.6); q = 1 - max(0, z) * .2; boulder(2.7 * math.cos(a) * q, 2.9 * math.sin(a) * q, z, rnd.uniform(.9, 1.4), 40 + k)
    lathe([(0, 0), (2.4, 0), (2.3, 1.4), (1.5, 2.4), (0, 2.7)], "Dark", 0, -.6, 20)
def cactus():
    def arm(pts, r):
        for (a, b, c), (d, e, f) in zip(pts, pts[1:]): tube(a, b, c, d, e, f, r, "Tint", 12)
        for p in pts[1:]: ball(*p, r, r, r, "Tint", 12)
    arm([(0, 0, 0), (0, 2.25, 0)], .17); arm([(0, .95, 0), (.4, 1.0, 0), (.42, 1.65, 0)], .11); arm([(0, 1.25, 0), (-.36, 1.3, 0), (-.38, 1.85, 0)], .1)
    for k in range(8):
        a = k * math.pi / 4; tube(.17 * math.cos(a), 0, .17 * math.sin(a), .17 * math.cos(a), 2.25, .17 * math.sin(a), .022, "Tint", 5)
    ball(0, 2.44, 0, .07, .06, .07, "Petal", 10); ball(.42, 1.78, 0, .045, .04, .045, "Petal", 8)
def log():
    lying(0, .26, 0, .25, 2.4, "Trunk", n=18); [lying(s * 1.2, .26, 0, .21, .02, "Wood", n=18) for s in (-1, 1)]; tube(.5, .4, 0, .75, .85, .08, .06, "Trunk", 8); ball(-.4, .5, .05, .3, .06, .16, "Leaf", 12)
def stump(): cyl(0, 0, 0, .42, .5, "Trunk", .34, n=18); cyl(0, .5, 0, .32, .02, "Wood", n=18); [tube(.3 * math.cos(a), .12, .3 * math.sin(a), .55 * math.cos(a), 0, .55 * math.sin(a), .08, "Trunk", 7) for a in (0, 1.3, 2.6, 3.9, 5.2)]
def reeds():
    rnd = random.Random(2)
    for k in range(26):
        x, z = rnd.uniform(-.36, .36), rnd.uniform(-.36, .36); hh = rnd.uniform(.8, 1.3); tube(x, 0, z, x + rnd.uniform(-.08, .08), hh, z + rnd.uniform(-.08, .08), .012, "Leaf", 4, .004)
        if k % 4 == 0: tube(x, hh * .82, z, x, hh, z, .026, "Trunk", 7)
def crystal():
    rnd = random.Random(8)
    for k in range(9):
        a = k * .7; r = 0 if k == 0 else rnd.uniform(.25, .6); hh = 2.1 if k == 0 else rnd.uniform(.7, 1.5); lean = r * .55; x, z = r * math.cos(a), r * math.sin(a); w = .26 if k == 0 else rnd.uniform(.12, .2)
        tube(x, 0, z, x * (1 + lean), hh * .8, z * (1 + lean), w, "Tint", 6); tube(x * (1 + lean), hh * .8, z * (1 + lean), x * (1 + lean * 1.2), hh, z * (1 + lean * 1.2), w, "Tint", 6, .01)
    for k in range(7): boulder(.55 * math.cos(k * .9), .02, .5 * math.sin(k * .9), .22, k)
def sunflower():
    tube(0, 0, 0, .02, 1.6, 0, .02, "Leaf", 7); lying(.02, 1.62, -.05, .11, .05, "Trunk", 'Z', 16)
    for k in range(14): a = k * 2 * math.pi / 14; ball(.02 + .17 * math.cos(a), 1.62 + .17 * math.sin(a), -.04, .075, .04 if abs(math.cos(a)) > .7 else .075, .012, "PetalB", 8)
    for y, s in ((.5, 1), (.8, -1), (1.1, 1)): ball(s * .12, y, 0, .13, .025, .07, "Leaf", 8)
def iceberg():
    height((9, 7), 9, lambda x, z: 4.5 * max(0, 1 - (math.hypot(x / 4.5, z / 3.5)) ** 2) ** .6 * (.75 + .5 * fbm(x * .35, z * .35, 4)), ["Ice", "Snow"], lambda x, y, z, up: "Snow" if up > .72 else "Ice")

# ---- castles and legends ----

def battlement(x0, x1, z0, z1, y, n, t=.45, m="Tint"):
    for i in range(n): k = (i + .5) / n; box(x0 + (x1 - x0) * k, y, z0 + (z1 - z0) * k, abs(x1 - x0) / n * .55 + t * (x0 == x1), .55, abs(z1 - z0) / n * .55 + t * (z0 == z1), m, .02)
def round_tower(x, z, r, h, roof=3.2, flag=True, m="Tint"):
    cyl(x, 0, z, r * 1.08, h * .12, m, r, n=32); cyl(x, h * .1, z, r, h * .9, m, r * .96, n=32); cyl(x, h - .5, z, r * .96, .6, m, r * 1.18, n=32); cyl(x, h, z, r * 1.18, .25, m, n=32)
    for k in range(10): a = k * math.pi / 5; bpy.ops.mesh.primitive_cube_add(size=1, location=P(x + r * 1.08 * math.cos(a), h + .5, z + r * 1.08 * math.sin(a)), rotation=(0, 0, a)); o = bpy.context.object; o.scale = (.3, .42, .55); finish(o, m, .02)
    if roof: cyl(x, h + .3, z, r * .98, roof, "Roof", .03, n=32)
    if flag: cyl(x, h + .3 + roof, z, .035, 1.3, "Dark", n=8); prismz([(x, h + roof + 1.5), (x + .9, h + roof + 1.25), (x, h + roof + 1.0)], z - .012, z + .012, "Berry")
    for y in (h * .35, h * .62, h * .84):
        for a in (-math.pi / 2, math.pi, 0, math.pi / 2): bpy.ops.mesh.primitive_cube_add(size=1, location=P(x + r * .985 * math.cos(a), y, z + r * .985 * math.sin(a)), rotation=(0, 0, a)); o = bpy.context.object; o.scale = (.08, .22, .85); finish(o, "Dark", .02)
def castle():
    for sx in (-1, 1):
        for sz in (-1, 1): round_tower(sx * 7.6, sz * 7.6, 1.5, 7.4, 3.0)
    for s in (-1, 1): box(s * 7.6, 0, 0, 1.1, 5, 12.6, bevel=.02); battlement(s * 8.05, s * 8.05, -6.1, 6.1, 5, 11, .3); box(s * 7.6, 1.2, 0, 1.2, .16, 12.6, "Stone", .02)
    box(0, 0, 7.6, 12.6, 5, 1.1, bevel=.02); battlement(-6.1, 6.1, 8.05, 8.05, 5, 11, .3)
    for s in (-1, 1): box(s * 4.3, 0, -7.6, 4, 5, 1.1, bevel=.02); battlement(s * 2.7, s * 6.1, -8.05, -8.05, 5, 4, .3); round_tower(s * 2.1, -7.9, .95, 6.4, 0, False)
    box(0, 3.4, -7.7, 3.4, 2.6, 1.5, bevel=.02); battlement(-1.2, 1.2, -8.4, -8.4, 6, 3, .3); box(0, 0, -7.3, 2.6, 3.4, .16, "Door", .02)
    for i in range(6): box(-1 + i * .4, .1, -7.42, .06, 3.3, .05, "Metal", .005)
    for y in (.7, 1.5, 2.3, 3.1): box(0, y, -7.42, 2.5, .06, .05, "Metal", .005)
    box(0, 0, 0, 14, .1, 14, "Paving", .02); box(0, 0, 2.4, 7.4, 8.2, 6.2, bevel=.03); battlement(-3.4, 3.4, -.55, -.55, 8.2, 7, .3); battlement(-3.4, 3.4, 5.35, 5.35, 8.2, 7, .3); [battlement(s * 3.55, s * 3.55, -.4, 5.2, 8.2, 6, .3) for s in (-1, 1)]
    for s in (-1, 1): round_tower(s * 3.7, -.7, .9, 9.6, 2.6)
    round_tower(0, 3.4, 1.7, 12, 3.8); box(0, .1, -.75, 1.7, 2.7, .12, "Door", .02); lying(0, 5.6, -.72, .7, .1, "Window", 'Z', 24); ring(0, 5.6, -.75, .72, .07, "Stone", 'Z')
    for x in (-2.2, 2.2):
        for y in (1.6, 4.6): box(x, y, -.72, .55, 1.4, .1, "Window", .02); box(x, y - .12, -.76, .75, .12, .16, "Stone", .02)
def castle_wall():
    box(0, 0, 0, 6, 4.4, 1.3, bevel=.01); box(0, 1.0, 0, 6, .14, 1.42, "Stone", .01); box(0, 4.3, 0, 6, .16, 1.5, "Stone", .01)
    for s in (-1, 1): [box(-2.5 + i * 1.0, 4.45, s * .62, .6, .55, .24, bevel=.015) for i in range(6)]
    for x in (-1.5, 1.5): box(x, 2.0, -.66, .12, .9, .03, "Dark", 0); box(x, 2.0, .66, .12, .9, .03, "Dark", 0)
def watchtower():
    round_tower(0, 0, 1.7, 8, 3, True); box(0, 0, -1.72, 1.0, 2.1, .2, "Door", .02); box(0, 2.1, -1.74, 1.2, .16, .26, "Stone", .02)
def cottage():
    box(0, 0, 0, 5.4, 2.3, 4.4, "Light", .02); box(0, 0, 0, 5.5, .4, 4.5, "Stone", .03)
    pts = [(-3.0, 1.75), (-2.6, 2.35), (0, 4.35), (2.6, 2.35), (3.0, 1.75), (2.75, 1.7), (0, 3.9), (-2.75, 1.7)]; prism([(z * .9, y) for z, y in pts], -3, 3, "Hay", .05); prism([(-2.2, 2.2), (0, 3.95), (2.2, 2.2)], -2.68, 2.68, "Light"); lying(0, 4.35, 0, .16, 6.1, "Hay", n=12)
    for x in (-2.7, -1.35, 1.35, 2.7): box(x, 0, -2.22, .14, 2.3, .08, "Tint", .01); box(x, 0, 2.22, .14, 2.3, .08, "Tint", .01)
    for z in (-2.22, 2.22): box(0, 1.12, z, 5.4, .13, .08, "Tint", .01); box(0, 2.2, z, 5.4, .13, .08, "Tint", .01)
    box(0, .1, -2.24, .95, 2.0, .1, "Door", .03); [window(x, 1.0, 2.2, .7, .8, 'z', -1) for x in (-2.0, 2.0)]; [window(x, 1.0, 2.2, .8, .8, 'z', 1) for x in (-1.5, 1.5)]
    box(2.0, 2.4, .7, .7, 2.4, .7, "Stone", .05); box(2.0, 4.75, .7, .85, .15, .85, "Stone", .03); box(0, 0, -2.6, 1.3, .12, .6, "Stone", .04)
    for x in (-2.0, 2.0): box(x, .82, -2.4, .85, .2, .24, "Wood", .02); [ball(x - .3 + i * .15, 1.08, -2.4, .08, .08, .08, "Petal" if i % 2 else "PetalB", 8) for i in range(5)]
def temple():
    for i in range(3): box(0, i * .28, 0, 10 - i * .6, .28, 14 - i * .6, bevel=.02)
    y = .84
    def column(x, z): cyl(x, y, z, .48, .2, n=20); cyl(x, y + .2, z, .38, 4.0, "Tint", .32, n=20); cyl(x, y + 4.2, z, .33, .22, "Tint", .5, n=20); box(x, y + 4.4, z, 1.05, .16, 1.05, bevel=.01)
    for i in range(6):
        for z in (-6.1, 6.1): column(-3.9 + i * 1.56, z)
    for k in range(1, 7):
        for s in (-1, 1): column(s * 3.9, -6.1 + k * 12.2 / 7)
    box(0, y + 4.56, 0, 9, .5, 13.2, bevel=.02); box(0, y + 5.06, 0, 9.4, .16, 13.6, "Stone", .02); prismz([(-4.7, y + 5.2), (4.7, y + 5.2), (0, y + 6.7)], -6.7, 6.7, "Tint", .02); prismz([(-4.9, y + 5.15), (0, y + 6.66), (4.9, y + 5.15), (4.9, y + 5.35), (0, y + 6.9), (-4.9, y + 5.35)], -6.95, 6.95, "Roof")
    box(0, y, .6, 5.4, 4.5, 8.8, bevel=.02); box(0, y, -3.85, 1.7, 3.2, .12, "Door", .02)
def pagoda():
    box(0, 0, 0, 8, .5, 8, "Stone", .04); y = .5
    for k in range(5):
        w = 5.4 - k * .75; box(0, y, 0, w, 1.55, w, "Tint", .02)
        for s in (-1, 1): [box(s * w * .5, y, z * w * .5, .16, 1.55, .16, "Dark", .02) for z in (-1, 1)]; window(0, y + .45, w / 2, w * .4, .75, 'x', s); window(0, y + .45, w / 2, w * .4, .75, 'z', s) if k or s > 0 else None
        e = w / 2 + 1.05
        vs = []; fs = []; n = 8
        for side in range(4):
            for i in range(n + 1):
                t = i / n * 2 - 1; lift = .42 * abs(t) ** 3
                for rr, yy in ((e, y + 1.5 + lift), (w / 2 * .72, y + 2.2)):
                    a, b = (t * rr, -rr); c = [(a, b), (-b, a), (-a, -b), (b, -a)][side]; vs.append((c[0], yy, c[1]))
            base = side * (n + 1) * 2
            for i in range(n): q = base + i * 2; fs.append((q, q + 2, q + 3, q + 1))
        surface_mesh(vs, fs, ["Roof"], lambda *a: "Roof"); surface_mesh([(a, b - .14, c) for a, b, c in vs], [tuple(reversed(f)) for f in fs], ["Dark"], lambda *a: "Dark"); y += 2.1
    box(0, y - .1, 0, 1.6, .4, 1.6, "Roof", .02); cyl(0, y + .2, 0, .09, 1.9, "Gold", .03, n=10); [ring(0, y + .6 + i * .28, 0, .3 - i * .05, .04, "Gold", 'Y', 18) for i in range(4)]; box(0, .5, -2.74, 1.3, 1.4, .08, "Door", .02); box(0, 0, -4.1, 2, .25, .6, "Stone", .03)
def igloo():
    n = 9
    for r in range(6):
        a0, a1 = r * math.pi / 12.6, (r + 1) * math.pi / 12.6; m = max(5, int(16 * math.cos(a0)))
        for k in range(m):
            a = 2 * math.pi * (k + .5 * (r % 2)) / m; am = (a0 + a1) / 2; x, z = 1.95 * math.cos(am) * math.cos(a), 1.95 * math.cos(am) * math.sin(a) + .5
            if r < 3 and z < -.9 and abs(x) < .7: continue
            bpy.ops.mesh.primitive_cube_add(size=1, location=P(x, 1.95 * math.sin(am), z), rotation=(0, 0, 0)); o = bpy.context.object; o.rotation_euler = Vector(P(x, 1.95 * math.sin(am), z - .5)).to_track_quat('Z', 'Y').to_euler(); o.scale = (2 * math.pi * 1.95 * math.cos(am) / m * .94, .54, .32) if False else (.52, 2 * math.pi * 1.95 * math.cos(am) / m * .95, .3); finish(o, "Snow", .05)
    lathe([(1.88 * math.cos(q * math.pi / 20), 1.88 * math.sin(q * math.pi / 20)) for q in range(11)], "Ice", 0, .5, 28)
    for i in range(7): a = math.pi * (i + .5) / 7; [slab(.82 * math.cos(a), .82 * math.sin(a), z, a) for z in (-1.35, -1.85)]
    prismz([(.7 * math.cos(q * math.pi / 12), .7 * math.sin(q * math.pi / 12)) for q in range(13)], -1.98, -1.2, "Dark")
def slab(x, y, z, a): bpy.ops.mesh.primitive_cube_add(size=1, location=P(x, y, z), rotation=(0, a - math.pi / 2, 0)); o = bpy.context.object; o.scale = (.38, .5, .26); return finish(o, "Snow", .04)
def ruins():
    rnd = random.Random(5); box(0, 0, 0, 7.6, .18, 5.6, "Paving", .03)
    for i, (x, z, hh) in enumerate(((-3, -2, 3.8), (-1, -2, 2.0), (1, -2, 3.8), (3, -2, 1.0), (-3, 2, 3.8), (3, 2, 2.7))): cyl(x, .15, z, .42, .25, n=18); cyl(x, .4, z, .32, hh - .4, "Tint", .3, n=18); (hh > 3.5) and box(x, hh, z, .95, .2, .95, bevel=.02)
    box(-2, 3.98, -2, 0.01, .01, .01); box(-3, 3.98, 0, .8, .5, 4.9, bevel=.05); lying(1.4, .48, .8, .3, 2.2, "Tint", n=18); lying(-.9, .45, 1.5, .28, 1.2, "Tint", 'Z', 18)
    for k in range(16): boulder(rnd.uniform(-3.4, 3.4), .2, rnd.uniform(-2.5, 2.5), rnd.uniform(.12, .32), k, .8, "Tint")
    for x, z in ((2.6, 1.2), (-1.8, -1.2), (.4, 2.2)): blob(x, .35, z, .4, "Leaf", .3, 2, int(x * 7), .7)
def arch():
    for s in (-1, 1):
        box(s * 2.9, 0, 0, 2.2, 6, 2.6, bevel=.02); box(s * 2.9, 0, 0, 2.5, .6, 2.9, "Stone", .03); [cyl(s * 2.9 + q * .8, .6, -1.42, .17, 4.6, "Light", .15, n=14) for q in (-1, 1)]; [cyl(s * 2.9 + q * .8, .6, 1.42, .17, 4.6, "Light", .15, n=14) for q in (-1, 1)]
    prismz([(-1.8, 5.99), (-1.8, 4)] + [(-1.8 * math.cos(a * math.pi / 14), 4 + 1.8 * math.sin(a * math.pi / 14)) for a in range(1, 14)] + [(1.8, 4), (1.8, 5.99)], -1.3, 1.3)
    box(0, 5.95, 0, 8.3, .35, 3.1, "Stone", .03); box(0, 6.3, 0, 7.8, 1.3, 2.7, bevel=.02); box(0, 7.55, 0, 8.2, .3, 3.0, "Stone", .03); box(0, 6.55, -1.37, 4.6, .8, .06, "Gold", .02)
def obelisk():
    box(0, 0, 0, 2, .4, 2, "Stone", .04); box(0, .4, 0, 1.5, .7, 1.5, "Stone", .04); bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=.72, radius2=.5, depth=7, location=P(0, 4.6, 0), rotation=(0, 0, math.pi / 4)); finish(bpy.context.object, "Tint", smooth=False)
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=.5, radius2=.01, depth=.9, location=P(0, 8.55, 0), rotation=(0, 0, math.pi / 4)); finish(bpy.context.object, "Gold", smooth=False); [box(0, 1.6 + i * .8, -.53 + i * .022, .4, .35, .06, "Stone", .01) for i in range(6)]
def stonehenge():
    rnd = random.Random(3); n = 12
    def stone(x, y, z, w, hh, d, a): bpy.ops.mesh.primitive_cube_add(size=1, location=P(x, y + hh / 2, z), rotation=(rnd.uniform(-.03, .03), rnd.uniform(-.03, .03), a)); o = bpy.context.object; o.scale = (d, w, hh); o = finish(o, "Tint", .12); return o
    for k in range(n):
        a = 2 * math.pi * k / n; x, z = 5.3 * math.cos(a), 5.3 * math.sin(a)
        if k not in (4, 9): stone(x, 0, z, 1.25, 3.3, .7, a)
        if k not in (3, 4, 8, 9): b = a + math.pi / n; stone(5.15 * math.cos(b), 3.28, 5.15 * math.sin(b), 2.75, .6, .75, b)
    for a in (.5, 2.1, 3.7): [stone(2.5 * math.cos(a) + s * .85 * -math.sin(a), 0, 2.5 * math.sin(a) + s * .85 * math.cos(a), .9, 3.4, .7, a) for s in (-1, 1)]; stone(2.5 * math.cos(a), 3.38, 2.5 * math.sin(a), 2.7, .6, .8, a)
    stone(0, 0, 0, 1.8, .5, 1, .4)
def cannon():
    lathe_x = [(-1.15, .13), (-1.1, .17), (-.95, .14), (.35, .19), (.75, .22), (.95, .2), (1.02, .08)]
    for (z0, r0), (z1, r1) in zip(lathe_x, lathe_x[1:]): tube(0, .82 - z0 * .12, z0, 0, .82 - z1 * .12, z1, r0, "Tint", 24, r1)
    ball(0, .69, 1.08, .09, .09, .09, "Tint", 14)
    for s in (-1, 1):
        prism([(-.35, .45), (.1, .8), (.35, .75), (1.2, .12), (1.2, .02), (1.0, .02), (-.2, .38)], s * .3 - .05, s * .3 + .05, "Wood", .01); ring(s * .45, .5, 0, .45, .05, "Wood"); lying(s * .45, .5, 0, .1, .12, "Metal", n=14)
        for k in range(8): a = k * math.pi / 4; tube(s * .45, .5, 0, s * .45, .5 + .43 * math.cos(a), .43 * math.sin(a), .025, "Wood", 6)
    lying(0, .5, 0, .05, 1.0, "Metal", n=10); [ball(-.2 + i * .2, .1, -.9 if False else 1.45, .1, .1, .1, "Dark", 14) for i in range(3)]; ball(-.1, .27, 1.45, .1, .1, .1, "Dark", 14); ball(.1, .27, 1.45, .1, .1, .1, "Dark", 14)
def catapult():
    for s in (-1, 1):
        box(s * .75, .35, 0, .18, .22, 3.4, "Tint", .02); tube(s * .75, .5, -.9, s * .75, 1.9, -.1, .08, "Tint", 8); tube(s * .75, .5, .7, s * .75, 1.9, -.1, .08, "Tint", 8)
        for z in (-1.2, 1.2): ring(s * .95, .4, z, .34, .06, "Wood"); lying(s * .95, .4, z, .1, .14, "Metal", n=12); [tube(s * .95, .4, z, s * .95, .4 + .32 * math.cos(k * math.pi / 3), z + .32 * math.sin(k * math.pi / 3), .03, "Wood", 6) for k in range(6)]
    for z in (-1.5, 0, 1.5): box(0, .35, z, 1.5, .18, .18, "Tint", .02)
    lying(0, 1.9, -.1, .09, 1.7, "Tint", n=12); tube(0, .7, -.4, 0, 2.5, 1.45, .07, "Wood", 10); ball(0, 2.5, 1.5, .27, .16, .27, "Metal", 16); blob(0, 2.62, 1.5, .2, "Rock", .12, 2, 3); lying(0, .8, -.35, .14, 1.4, "Hay", n=12)
def treasure_chest():
    box(0, 0, 0, .9, .38, .55, "Tint", .02); prism([(-.275, .0), (.275, .0)] + [(.275 * math.cos(a * math.pi / 10), .22 * math.sin(a * math.pi / 10)) for a in range(1, 10)], -.45, .45, "Tint"); o = parts.pop(); o.rotation_euler = (math.radians(38), 0, 0); o.location = P(0, .5, .16); finish(o, "Tint")
    for x in (-.36, 0, .36): box(x, 0, 0, .07, .385, .565, "Gold", .008)
    box(0, .2, -.285, .14, .16, .03, "Gold", .01); rnd = random.Random(1)
    for k in range(60): a, r = rnd.uniform(0, 6.3), rnd.uniform(0, 1); cyl(.38 * r * math.cos(a), .36 + .1 * (1 - r) + rnd.uniform(0, .03), .2 * r * math.sin(a), .035, .01, "Gold", n=10)
    ball(.12, .47, -.05, .045, .045, .045, "Berry", 6); ball(-.15, .46, -.08, .04, .04, .04, "SirenBlue", 6)
def dragon():
    spine = [(0, 1.9, -3.6, .2), (0, 2.5, -3.2, .26), (0, 2.75, -2.6, .3), (0, 2.5, -2.0, .36), (0, 2.1, -1.4, .55), (0, 1.9, -.5, .85), (0, 1.75, .5, .85), (0, 1.5, 1.4, .55), (0, 1.15, 2.2, .36), (0, .8, 3.1, .24), (.3, .5, 3.9, .15), (.8, .35, 4.5, .07)]
    for (a, b, c, r), (d, e, f, q) in zip(spine, spine[1:]): tube(a, b, c, d, e, f, r, "Tint", 18, q)
    for a, b, c, r in spine[1:-1]: ball(a, b, c, r, r, r, "Tint", 18)
    ball(0, 1.65, 0, .7, .6, 1.5, "PetalB", 20); prism([(-3.5, 1.65), (-4.35, 1.72), (-4.4, 1.9), (-3.9, 2.1), (-3.5, 2.25), (-3.3, 2.0)], -.2, .2, "Tint", .05); prism([(-3.5, 1.62), (-4.2, 1.5), (-4.2, 1.6), (-3.5, 1.7)], -.15, .15, "Tint", .02)
    for s in (-1, 1):
        ball(s * .17, 2.12, -3.75, .055, .055, .07, "Glow", 10); tube(s * .14, 2.2, -3.45, s * .26, 2.7, -2.95, .06, "Light", 8, .01); [cyl(s * .12, 1.62, -4.25 + i * .15, .022, .09, "Light", .002, n=6) for i in range(4)]
        for z, k in ((-1.0, 1.0), (.9, 1.15)): tube(s * .6, 1.6, z, s * 1.0, .85, z + .25, .26 * k, "Tint", 12, .17); tube(s * 1.0, .85, z + .25, s * .95, .15, z - .05, .16, "Tint", 12, .12); ball(s * .95, .12, z - .2, .17, .12, .3, "Tint", 12); [tube(s * .95 + q * .1, .08, z - .42, s * .95 + q * .12, .02, z - .62, .035, "Light", 6, .004) for q in (-1, 0, 1)]
        root, wrist = (s * .5, 2.5, -.7), (s * 2.4, 4.6, -.9); tips = [(s * 4.4, 4.3, -.6), (s * 4.3, 3.3, .6), (s * 3.3, 2.7, 1.6), (s * 1.6, 2.4, 1.9)]
        tube(*root, *wrist, .13, "Tint", 10, .07); [tube(*wrist, *t, .06, "Tint", 8, .02) for t in tips]
        pts = [root, wrist] + tips; surface_mesh(pts, [(1, 2, 3), (1, 3, 4), (1, 4, 5), (1, 5, 0)], ["Berry"], lambda *a: "Berry"); surface_mesh([(x, y - .015, z) for x, y, z in pts], [(3, 2, 1), (4, 3, 1), (5, 4, 1), (0, 5, 1)], ["Berry"], lambda *a: "Berry")
    for k in range(15): t = k / 14 * 10.2; i = min(10, int(t)); f = t - i; a, b = spine[i], spine[i + 1]; x, y, z, r = [a[j] + (b[j] - a[j]) * f for j in range(4)]; hh = .16 + r * .32; prism([(z - .12, y + r * .85), (z + .16, y + r * .85), (z + .14, y + r * .9 + hh)], x - .025, x + .025, "PetalB")
def knight():
    for s in (-1, 1): cyl(s * .12, .08, 0, .085, .8, "Tint", .1, n=14); box(s * .12, 0, -.05, .14, .1, .32, "Tint", .03); ball(s * .12, .48, -.05, .09, .1, .08, "Tint", 12); ball(s * .3, 1.42, 0, .13, .12, .13, "Tint", 14)
    lathe([(0, .82), (.2, .84), (.19, 1.0), (.24, 1.3), (.2, 1.48), (.08, 1.54), (0, 1.54)], "Tint", n=20); lathe([(.2, .95), (.26, .72), (.24, .7), (.17, .92)], "Tint", n=20); ball(0, 1.7, 0, .14, .17, .15, "Tint", 18); box(0, 1.69, -.14, .2, .025, .04, "Dark", .005); box(0, 1.82, .02, .03, .16, .24, "Berry", .02)
    tube(.32, 1.4, 0, .42, 1.1, -.05, .06, "Tint", 10); tube(.42, 1.1, -.05, .38, .98, -.24, .055, "Tint", 10); tube(-.32, 1.4, 0, -.4, 1.1, -.08, .06, "Tint", 10); tube(-.4, 1.1, -.08, -.3, 1.05, -.22, .055, "Tint", 10)
    box(.38, .02, -.27, .05, .95, .015, "Chrome", .004); box(.38, .95, -.27, .22, .035, .04, "Gold", .008); cyl(.38, .98, -.27, .018, .17, "Trunk", n=8); prismz([(-.52, 1.4), (-.14, 1.4), (-.14, 1.05), (-.33, .75), (-.52, 1.05)], -.32, -.28, "Berry", .01); box(-.33, .85, -.325, .05, .5, .01, "Gold", .003); box(-.33, 1.18, -.325, .3, .05, .01, "Gold", .003)
def pirate_ship():
    sec = [(-9, .3, 4.4), (-7.5, 1.5, 3.7), (-5, 2.4, 3.1), (0, 2.7, 2.8), (5, 2.5, 3.2), (8, 2.1, 4.6), (9, 1.9, 5.0)]
    vs, fs = [], []
    for z, w, y in sec:
        for t in range(9): a = (t / 8 - .5) * math.pi; vs.append((w * math.sin(a), y * (1 - math.cos(a) ** .7) if abs(t - 4) < 4 else y, z))
    for i in range(len(sec) - 1):
        for t in range(8): q = i * 9 + t; fs.append((q, q + 1, q + 10, q + 9))
    fs.append(tuple(range(9))); fs.append(tuple(range(54, 63))); surface_mesh(vs, fs, ["Tint"], lambda *a: "Tint", smooth=True)
    deck = [(w * .97 * s, 2.55, z) for s in (1,) for z, w, y in sec[1:]] + [(-w * .97, 2.55, z) for z, w, y in reversed(sec[1:])]; surface_mesh(deck, [tuple(range(len(deck)))], ["Wood"], lambda *a: "Wood")
    box(0, 2.5, 7, 4.2, 1.7, 4, "Wood", .04); box(0, 4.2, 7, 4.5, .14, 4.2, "Tint", .03); [box(x, 3.0, 9.05, .7, .8, .08, "Glow", .02) for x in (-1.2, 0, 1.2)]
    for s in (-1, 1): [box(s * 2.5, 1.7, z, .3, .42, .5, "Dark", .02) for z in (-3.5, -1.5, .5, 2.5)]; [cyl(s * 2.2, 4.3, z, .05, .7, "Tint", n=8) for z in (5.2, 6.4, 7.6, 8.8)]; box(s * 2.2, 4.95, 7, .09, .09, 3.9, "Tint", .02)
    for z, hh, w in ((-4.5, 11, 5.4), (0, 13.4, 6.4), (5.2, 11.2, 5)):
        cyl(0, 2.4, z, .2, hh - 2.4, "Trunk", .1, n=12)
        for j, (y0, h1, k) in enumerate(((3.9, 3.2, 1.0), (7.5, 2.5, .8))):
            if y0 + h1 > hh: continue
            lying(0, y0 + h1, z - .15, .08, w * k + .4, "Trunk", n=8); vs2 = []; n = 8
            for a in range(n + 1):
                for b in range(n + 1): u, v = a / n * 2 - 1, b / n; vs2.append((u * w * k / 2 * (1 - .08 * (1 - v)), y0 + h1 * v, z - .15 - .9 * math.sin(math.pi * v * .9) * (1 - u * u * .5)))
            f2 = [(a * 9 + b, a * 9 + b + 1, a * 9 + b + 10, a * 9 + b + 9) for a in range(n) for b in range(n)]; surface_mesh(vs2, f2, ["Cloth"], lambda *a: "Cloth", smooth=True); surface_mesh([(x, y, q + .03) for x, y, q in vs2], [tuple(reversed(f)) for f in f2], ["Cloth"], lambda *a: "Cloth", smooth=True)
    tube(0, 4.0, -8.5, 0, 5.6, -11, .13, "Trunk", 10, .06); box(.75, 13.2, 0, 1.4, .8, .03, "Dark", .005); ball(.75, 13.65, -.02, .16, .17, .05, "Light", 12); cyl(0, 11, 0, .55, .7, "Wood", .7, n=16)
    for s in (-1, 1): [tube(s * 2.5, 2.9, z + q, 0, hh - 1, z, .025, "Trunk", 5) for z, hh in ((-4.5, 11), (0, 13)) for q in (-.8, .8)]

# ---- more of the city ----

def metro_station():
    for s in (-1, 1): box(s * 2.0, 0, .4, .2, 1.05, 6.6, "Stone", .03); box(s * 2.0, 1.05, .4, .06, .85, 6.4, "Window", .01); [cyl(s * 2.0, 0, z, .07, 3.0, "Metal", n=12) for z in (-2.8, -.7, 1.5, 3.6)]
    box(0, 0, 3.7, 4.2, 2.9, .2, "Stone", .03); box(0, 0, .4, 3.8, .02, 6.6, "Dark", 0)
    for i in range(9): box(0, 0, -2.5 + i * .3, 3.7, .34 - i * .035, .3, "Paving", .01)
    box(0, .03, 1.9, 3.7, .01, 3.4, "Dark", 0); box(0, .05, 3.5, 3.6, 2.2, .06, "Dark", 0)
    vs, fs = [], []
    for z in (-3.5, 4.1):
        for k in range(13): a = math.pi * k / 12; vs.append((2.4 * math.cos(a), 2.85 + .75 * math.sin(a), z))
    for k in range(12): fs.append((k, k + 1, k + 14, k + 13))
    surface_mesh(vs, fs, ["Glass"], lambda *a: "Glass", smooth=True); surface_mesh([(x * .985, y - .04, z) for x, y, z in vs], [tuple(reversed(f)) for f in fs], ["Metal"], lambda *a: "Metal", smooth=True)
    [ring(0, 2.85, z, .01, .01) if False else tube(-2.4, 2.86, z, 2.4, 2.86, z, .06, "Tint", 10) for z in (-3.4, 4.0)]; box(0, 2.45, -3.45, 4.4, .5, .14, "Tint", .03); words("METRO", 0, 2.7, -3.53, .4, "Light")
    cyl(2.75, 0, -3.3, .07, 3.0, "Metal", n=12); lying(2.75, 3.0 + .3, -3.3, .42, .16, "Tint", 'Z', 32); words("M", 2.75, 3.3, -3.39, .6, "Light"); words("M", 2.75, 3.3, -3.21, .01, "Light"); box(0, 2.42, .4, .12, .06, 5.5, "Glow", 0); box(-1.94, 1.2, -1.6, .02, .55, .9, "Screen", .005)
def station():
    box(0, 0, 1, 20, 5, 7, bevel=.02); box(0, 0, 1, 20.3, .5, 7.3, "Stone", .03); box(0, 4.9, 1, 20.5, .35, 7.5, "Stone", .03); prism([(-3.0, 5.2), (1, 7.0), (5.0, 5.2)], -10.3, 10.3, "Roof")
    box(0, 0, .2, 5.6, 7.6, 6.2, bevel=.02); prismz([(-3.1, 7.5), (3.1, 7.5), (0, 9.2)], -3.1, 3.4, "Roof"); lying(0, 6.5, -2.93, .75, .12, "Light", 'Z', 36); ring(0, 6.5, -2.98, .78, .08, "Dark", 'Z'); box(0, 6.5, -3.02, .06, .55, .03, "Dark", 0); box(.18, 6.47, -3.02, .4, .06, .03, "Dark", 0); words("STATION", 0, 5.0, -2.96, .62, "Light")
    for x in (-1.6, 0, 1.6): box(x, .1, -2.95, 1.2, 3.2, .1, "Door", .02); box(x, 1.0, -3.0, .8, 1.9, .04, "Window", 0); prismz([(x + .6 * math.cos(a * math.pi / 10), 3.3 + .6 * math.sin(a * math.pi / 10)) for a in range(11)], -3.0, -2.9, "Window")
    for x in (-8.6, -7, -5.4, -3.9, 3.9, 5.4, 7, 8.6): window(x, 1.2, 2.5, .95, 2.3, 'z', -1); window(x, 1.2, 4.5, .95, 2.3, 'z', 1)
    box(0, 3.6, -4.0, 19, .16, 2.4, "Metal", .02); [cyl(-8.8 + i * 2.93, 0, -5.0, .08, 3.6, "Dark", n=12) for i in range(7)]; box(0, 3.5, -4.0, 18, .04, .16, "Glow", 0)
def ferris_wheel():
    for s in (-1, 1):
        for x in (-4.6, 4.6): tube(x, 0, s * 1.6, 0, 8.3, s * .9, .2, "Light", 12)
        tube(-2.6, 3.7, s * 1.3, 2.6, 3.7, s * 1.3, .1, "Light", 8)
    lying(0, 8.3, 0, .32, 2.2, "Metal", 'Z', 20); box(0, 0, 0, 10, .25, 5, "Paving", .03); box(3.6, .25, -1.9, 1.1, 2.1, 1.0, "Tint", .04); box(3.6, 2.3, -1.9, 1.4, .15, 1.3, "Light", .03)
def ferris_wheel_spin():
    n = 12
    for s in (-1, 1):
        ring(0, 0, s * .7, 6.6, .1, "Tint", 'Z', 60); ring(0, 0, s * .7, 4.4, .055, "Light", 'Z', 48)
        for k in range(n): a = 2 * math.pi * k / n; tube(0, 0, s * .7, 6.6 * math.cos(a), 6.6 * math.sin(a), s * .7, .05, "Light", 6); ball(6.6 * math.cos(a + .26), 6.6 * math.sin(a + .26), s * .78, .1, .1, .06, "Glow", 8)
    for k in range(n): a = 2 * math.pi * k / n; tube(6.6 * math.cos(a), 6.6 * math.sin(a), -.7, 6.6 * math.cos(a), 6.6 * math.sin(a), .7, .06, "Metal", 8)
def ferris_wheel_cabin():
    box(0, -1.35, 0, 1.1, .5, 1.05, "Tint", .08); box(0, -.45, 0, 1.2, .14, 1.15, "Tint", .05); [cyl(x, -.9, z, .03, .5, "Light", n=6) for x in (-.45, .45) for z in (-.42, .42)]; box(0, -1.0, .3, .9, .1, .3, "Wood", .02); tube(0, 0, 0, 0, -.35, 0, .05, "Metal", 8)
def carousel():
    cyl(0, 0, 0, 3.9, .35, "Light", n=48); cyl(0, .35, 0, 3.7, .05, "Wood", n=48); cyl(0, .35, 0, .8, 3.2, "Tint", n=24); [box(.82 * math.cos(k * math.pi / 4), 1.2, .82 * math.sin(k * math.pi / 4), .1, 1.4, .1, "Mirror", .02) for k in range(8)]
def carousel_spin():
    for k in range(12):
        a = 2 * math.pi * k / 12; b = 2 * math.pi * (k + 1) / 12; vs = [(0, 5.4, 0), (3.9 * math.cos(a), 3.75, 3.9 * math.sin(a)), (3.9 * math.cos(b), 3.75, 3.9 * math.sin(b))]; m = "Tint" if k % 2 else "Light"; surface_mesh(vs, [(0, 1, 2)], [m], lambda *q, m=m: m); surface_mesh([(x, y - .05, z) for x, y, z in vs], [(2, 1, 0)], ["Light"], lambda *q: "Light")
        tube(3.88 * math.cos(a), 3.55, 3.88 * math.sin(a), 3.88 * math.cos(b), 3.55, 3.88 * math.sin(b), .16, "Gold" if k % 2 else "Tint", 8); ball(3.95 * math.cos(a), 3.55, 3.95 * math.sin(a), .1, .1, .1, "Glow", 8)
    ball(0, 5.4, 0, .2, .2, .2, "Gold", 14)
    for k in range(10):
        a = 2 * math.pi * k / 10; r = 3.1 if k % 2 else 2.2; x, z = r * math.cos(a), r * math.sin(a); up = 1.15 + .25 * math.sin(k * 2.1); cyl(x, .4, z, .035, 3.35, "Gold", n=8); t = (-math.sin(a), math.cos(a)); col = ["Light", "Trunk", "Dark", "Food", "Stone"][k % 5]
        tube(x - t[0] * .4, up, z - t[1] * .4, x + t[0] * .4, up, z + t[1] * .4, .2, col, 12); tube(x + t[0] * .35, up + .05, z + t[1] * .35, x + t[0] * .65, up + .55, z + t[1] * .65, .12, col, 10, .08); tube(x + t[0] * .6, up + .55, z + t[1] * .6, x + t[0] * .9, up + .42, z + t[1] * .9, .09, col, 10, .05)
        for q in (-.35, .35): [tube(x + t[0] * q + t[1] * s * .1, up - .1, z + t[1] * q - t[0] * s * .1, x + t[0] * (q * 1.6) + t[1] * s * .1, up - .7, z + t[1] * (q * 1.6) - t[0] * s * .1, .045, col, 6) for s in (-1, 1)]
        box(x, up + .17, z, .26, .06, .26, "Berry", .02)
def stadium():
    n = 48
    def oval(k, rx, rz): a = 2 * math.pi * k / n; c, s = math.cos(a), math.sin(a); e = .62; return (rx * math.copysign(abs(c) ** e, c), rz * math.copysign(abs(s) ** e, s))
    rows = [(20.5, 14.5, 0, 1.2), (22, 16, 1.2, 1.2), (22, 16, 1.2, 2.2), (24, 18, 2.2, 3.4), (26, 20, 3.4, 4.8), (28, 22, 4.8, 6.4), (29.5, 23.5, 6.4, 9.0)]
    prof = [(20.5, 14.5, 0), (20.5, 14.5, 1.1), (21.6, 15.6, 1.1)]
    for i in range(8): r = 21.6 + i; prof += [(r, r - 6, 1.1 + (i + 1) * .75), (r + 1, r - 5, 1.1 + (i + 1) * .75)]
    prof += [(29.8, 23.8, 8.4), (29.8, 23.8, 0)]
    vs = [(*[(x, y, z) for x, z in [oval(k, rx, rz)]][0],) for rx, rz, y in prof for k in range(n)]; fs = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(prof) - 1) for k in range(n)]
    cut = 4; surface_mesh(vs, fs, ["Tint", "Stone", "Light"], lambda x, y, z, up: "Light" if abs(x) > 29.3 or abs(z) > 23.3 else "Tint" if up > .5 else "Stone")
    roof = [(23.5, 17.5, 11.2), (30, 24, 9.6), (30, 24, 9.4), (23.5, 17.5, 11.0)]; vs = [(*[(x, y, z) for x, z in [oval(k, rx, rz)]][0],) for rx, rz, y in roof for k in range(n)]; surface_mesh(vs, [(i * n + k, i * n + (k + 1) % n, ((i + 1) % 4) * n + (k + 1) % n, ((i + 1) % 4) * n + k) for i in range(4) for k in range(n)], ["Light"], lambda *a: "Light")
    for k in range(0, n, 2): x, z = oval(k, 29.9, 23.9); cyl(x, 0, z, .22, 9.5, "Metal", n=8)
    box(0, 0, 0, 38, .06, 25, "Grass", 0); [box(x, .05, 0, 3.6, .03, 25, "Leaf", 0) for x in (-14.4, -7.2, 0, 7.2, 14.4)]; [box(0, .07, z, 34, .03, .16, "Light", 0) for z in (-10.8, 10.8)]; [box(x, .07, 0, .16, .03, 21.6, "Light", 0) for x in (-17, 0, 17)]; ring(0, .09, 0, 3, .07, "Light", 'Y', 40)
    for s in (-1, 1): [cyl(s * 17.1, .05, z, .07, 2.4, "Light", n=8) for z in (-2.6, 2.6)]; lying(s * 17.1, 2.45, 0, .07, 5.2, "Light", 'Z', 8); [box(s * 17 - s * 2.6, .07, z, 5.2, .03, .14, "Light", 0) for z in (-6, 6)]; box(s * 11.8, .07, 0, .14, .03, 12, "Light", 0)
    for x in (-1, 1): [(cyl(x * 27, 0, z * 21, .3, 13.4, "Metal", n=10), box(x * 27, 13, z * 21, 2.6, 1.4, .4, "Dark", .03), box(x * 26.95, 13.1, z * 20.75, 2.4, 1.2, .1, "Glow", .02)) for z in (-1, 1)]
    box(0, 0, -23.9, 7, 4.2, .8, "Dark", .05); box(0, 4.2, -24, 8, 1.4, .9, "Tint", .05); words("STADIUM", 0, 4.9, -24.5, 1.0, "Light")
def factory():
    box(0, 0, 0, 16, 5, 11, bevel=.02); box(0, 0, 0, 16.2, .5, 11.2, "Stone", .03)
    for i in range(4): x = -6 + i * 4; prismz([(x - 2, 5), (x + 2, 5), (x + 2, 7.2)], -5.4, 5.4, "Metal"); box(x + 1.96, 5.3, 0, .06, 1.6, 10, "Window", 0)
    for x in (-5.5, -2.5): cyl(x, 0, 4.2, .85, 11.4, "Brick", .62, n=24); ring(x, 11.3, 4.2, .66, .1, "Stone", 'Y'); ring(x, 9.8, 4.2, .72, .07, "Light", 'Y')
    for x in (-6.4, -4.2, -2.0): window(x, 1.4, 5.5, 1.5, 2.2, 'z', -1)
    box(3.5, 0, -5.52, 4.2, 3.6, .12, "Metal", .02); [box(3.5, .3 + i * .45, -5.6, 4.1, .05, .04, "Dark", 0) for i in range(7)]; box(7, 0, -5.52, 1, 2.2, .12, "Door", .02)
    for z in (-3, 0, 3): [window(z, 1.4, 8, 1.6, 2.2, 'x', s) for s in (-1, 1)]
    cyl(6, 5, 3.4, 1.1, 2.6, "Metal", n=24); tube(6, 6.5, 3.4, 1, 6.5, 4.2, .18, "Metal", 10)
def warehouse():
    box(0, 0, 0, 13.6, 5, 17.6, bevel=.01); prismz([(-7, 4.9), (7, 4.9), (0, 7)], -9, 9, "Metal"); [box(-6.4 + i * .8, .1, -8.83, .08, 4.8, .06, "Dark", 0) for i in range(17)]
    for x in (-3.6, 3.6): box(x, 0, -8.88, 4, 3.8, .1, "Metal", .02); [box(x, .3 + i * .5, -8.95, 3.9, .05, .04, "Dark", 0) for i in range(7)]
    box(0, 0, -8.88, 1.1, 2.2, .1, "Door", .02)
    for z in (-6, -3, 0, 3, 6): [window(z, 3.2, 6.8, 1.6, .9, 'x', s) for s in (-1, 1)]
def coffee_shop():
    box(0, 0, 1, 7.4, 3.9, 5, bevel=.02); box(0, 0, 1, 7.6, .3, 5.2, "Stone", .02); box(0, 3.85, 1, 7.8, .35, 5.4, "Wood", .03); box(-1.4, .5, -1.53, 3.8, 2.1, .08, "Window", .01); box(-1.4, .42, -1.56, 4.0, .1, .16, "Wood", .01); box(2.3, .1, -1.53, 1.1, 2.4, .1, "Door", .02); box(2.3, 1.1, -1.6, .7, 1.2, .03, "Window", 0)
    for i in range(9): slanted(-3.2 + i * .8, 2.85, -2.05, .8, .06, 1.25, "Berry" if i % 2 else "Light", -.42, .01)
    box(0, 3.1, -1.58, 4.6, .62, .1, "Wood", .03); words("COFFEE", 0, 3.4, -1.65, .5, "Light"); cyl(3.15, 4.2, -.9, .42, .75, "Light", .5, n=24); ring(3.7, 4.6, -.9, .2, .06, "Light", 'Z', 20); cyl(3.15, 4.93, -.9, .45, .02, "Trunk", n=24)
    for x in (-2.7, .1):
        cyl(x, 0, -2.75, .22, .04, "Dark", n=16); cyl(x, 0, -2.75, .035, .72, "Dark", n=8); cyl(x, .72, -2.75, .38, .04, "Wood", n=24)
        for s in (-1, 1): box(x + s * .62, .42, -2.75, .36, .04, .36, "Wood", .01); box(x + s * .79, .46, -2.75, .03, .42, .34, "Wood", .01); [cyl(x + s * .62 + a * .14, 0, -2.75 + b * .14, .015, .42, "Dark", n=6) for a in (-1, 1) for b in (-1, 1)]
    window(0, 1.2, 3.5, 1.6, 1.4, 'z', 1); [window(1.2, 1.2, 3.7, 1.6, 1.4, 'x', s) for s in (-1, 1)]
def clock_tower():
    box(0, 0, 0, 4.4, .6, 4.4, "Stone", .05); box(0, .6, 0, 3.6, 11.4, 3.6, bevel=.03)
    for sx in (-1, 1): [box(sx * 1.7, .6, sz * 1.7, .5, 11.4, .5, "Stone", .03) for sz in (-1, 1)]
    box(0, 12, 0, 4.2, .4, 4.2, "Stone", .04); box(0, 12.4, 0, 3.9, 3.2, 3.9, bevel=.03); box(0, 15.6, 0, 4.4, .35, 4.4, "Stone", .04); bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=3.0, radius2=.05, depth=3.6, location=P(0, 17.7, 0), rotation=(0, 0, math.pi / 4)); finish(bpy.context.object, "Copper", smooth=False); cyl(0, 19.4, 0, .06, .9, "Gold", n=8)
    for ax, s in (('Z', -1), ('Z', 1), ('X', -1), ('X', 1)):
        q = lambda u, v, d: (u, v, s * d) if ax == 'Z' else (s * d, v, u)
        lying(*q(0, 14, 1.98), 1.25, .08, "Glow", ax, 40); ring(*q(0, 14, 2.02), 1.27, .1, "Gold", ax, 40); x, y, z = q(0, 14.35, 2.05); box(x, y - .4, z, .1 if ax == 'Z' else .04, .95, .04 if ax == 'Z' else .1, "Dark", .005); x, y, z = q(.3, 14, 2.05); box(x, y - .05, z, .7 if ax == 'Z' else .04, .1, .04 if ax == 'Z' else .7, "Dark", .005)
        for y in (3.4, 6, 8.6): x, yy, z = q(0, y, 1.82); box(x, yy, z, .7 if ax == 'Z' else .06, 1.5, .06 if ax == 'Z' else .7, "Window", .01)
    box(0, .6, -1.86, 1.2, 2.3, .1, "Door", .02)
def crane():
    box(0, 0, 0, 3.4, .5, 3.4, "Stone", .04)
    def truss(a, b, w, n, m="Tint"):
        (x0, y0, z0), (x1, y1, z1) = a, b; vert = abs(y1 - y0) > abs(x1 - x0)
        for p in (-1, 1):
            for q in (-1, 1):
                o = (p * w / 2, 0, q * w / 2) if vert else (0, p * w / 2, q * w / 2); tube(x0 + o[0], y0 + o[1], z0 + o[2], x1 + o[0], y1 + o[1], z1 + o[2], .06, m, 6)
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n; f = lambda t: (x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, z0 + (z1 - z0) * t); A, B_ = f(t0), f(t1); s = 1 if k % 2 else -1
            for q in (-1, 1):
                if vert: tube(A[0] - s * w / 2, A[1], q * w / 2, B_[0] + s * w / 2, B_[1], q * w / 2, .035, m, 5); tube(q * w / 2, A[1], -s * w / 2, q * w / 2, B_[1], s * w / 2, .035, m, 5)
                else: tube(A[0], A[1] - s * w / 2, q * w / 2, B_[0], B_[1] + s * w / 2, q * w / 2, .035, m, 5)
    truss((0, .5, 0), (0, 19, 0), 1.3, 14); truss((-5, 19.6, 0), (14, 19.6, 0), 1.0, 16); tube(0, 20, 0, 0, 23, 0, .12, "Tint", 8); tube(0, 23, 0, 10, 20.1, 0, .04, "Dark", 6); tube(0, 23, 0, -4.6, 20.1, 0, .04, "Dark", 6)
    box(-4.2, 18.2, 0, 1.6, 1.5, 1.4, "Stone", .04); box(1.1, 18.1, -.9, 1.2, 1.4, 1.1, "Light", .05); box(1.1, 18.5, -1.47, 1.0, .8, .04, "Window", .01); box(9, 19.0, 0, .9, .25, .9, "Dark", .03); tube(9, 19, 0, 9, 8.4, 0, .03, "Dark", 5); box(9, 8.1, 0, .35, .35, .35, "Metal", .05); box(9, 7, 0, 2.2, .5, .6, "Wood", .02); [tube(9, 8.1, 0, 9 + s, 7.5, 0, .02, "Dark", 5) for s in (-1, 1)]
def greenhouse():
    prof = [(-2.4, 0), (-2.4, 2), (0, 3.3), (2.4, 2), (2.4, 0)]; prismz(prof, -3.9, 3.9, "Glass")
    for i in range(7): z = -3.92 + i * 1.307; [tube(a, b, z, c, d, z, .045, "Tint", 6) for (a, b), (c, d) in zip(prof, prof[1:])]
    for (x, y) in prof: tube(x, y, -3.92, x, y, 3.92, .045, "Tint", 6)
    box(0, 0, -3.95, 1.1, 2.1, .06, "Tint", .02); box(0, .2, -3.99, .85, 1.75, .03, "Window", 0); box(0, 0, 0, 5, .2, 8, "Stone", .02)
def bike_rack():
    for i in range(5): x = -1 + i * .5; [tube(x, 0, z, x, .6, z, .025, "Tint", 10) for z in (-.26, .26)]; [tube(x, .6 + .2 * math.sin(a * math.pi / 8), -.26 * math.cos(a * math.pi / 8), x, .6 + .2 * math.sin((a + 1) * math.pi / 8), -.26 * math.cos((a + 1) * math.pi / 8), .025, "Tint", 8) for a in range(8)]
    for z in (-.26, .26): box(0, 0, z, 2.4, .04, .08, "Metal", .01)
def swimming_pool():
    for s in (-1, 1): box(s * 5.55, 0, 0, .9, .16, 7, "Paving", .02); box(0, 0, s * 3.05, 10.2, .16, .9, "Paving", .02)
    box(0, 0, 0, 10.3, .02, 5.3, "Ice", 0); [box(0, .02, z, 9.6, .01, .12, "SirenBlue", 0) for z in (-1.3, 0, 1.3)]
    for s in (-1, 1): tube(4.6, .1, s * .28 + 1.6, 4.6, 1.0, s * .28 + 1.6, .03, "Chrome", 8); tube(4.6, 1.0, s * .28 + 1.6, 5.4, .16, s * .28 + 1.6, .03, "Chrome", 8)
    box(-5.55, .16, 0, .8, .35, .6, "Light", .03); box(-4.7, .5, 0, 2.4, .06, .5, "Tint", .02)
def tram():
    prism([(-6.9, .45), (-7, 1.4), (-6.5, 2.9), (-6.1, 3.0), (6.1, 3.0), (6.5, 2.9), (7, 1.4), (6.9, .45)], -1.2, 1.2, "Tint", .12); box(0, 1.35, 0, 2.44, 1.1, 11.6, "Window", .03); [box(0, 1.3, z, 2.46, 1.2, .16, "Tint", .01) for z in (-4.2, -1.4, 1.4, 4.2)]; box(0, .5, 0, 2.46, .22, 13.2, "Light", .02); box(0, .1, 0, 2.0, .4, 12, "Dark", .05)
    for s in (-1, 1):
        slanted(0, 2.02, s * 6.68, 2.0, 1.25, .1, "Window", s * -.34, .02); [box(x, .85, s * 6.98, .3, .2, .1, "Glow" if s < 0 else "Tail", .03) for x in (-.8, .8)]; box(0, 2.62, s * 6.62, 1.3, .24, .1, "Screen", .01)
        for z in (-2.8, 2.8): box(s * 1.22, .55, z, .03, 2.0, 1.2, "Window", .01); box(s * 1.24, .55, z, .02, 2.0, .05, "Dark", 0)
        for z in (-4.8, -3.6, 3.6, 4.8): lying(s * .85, .32, z, .32, .16, "Metal", n=20)
    box(0, 3.0, -2, 1.5, .18, 2.4, "Metal", .04); tube(0, 3.1, 1.0, 0, 3.3, .3, .035, "Dark", 6); tube(0, 3.3, .3, 0, 3.4, 1.0, .03, "Dark", 6); box(0, 3.38, 1.0, 1.5, .04, .1, "Dark", .01)
def coupe(l, w, h, cab, sport):
    f, b = -l / 2, l / 2
    body = prism([(f, .32), (f + .02, .55), (f + .25, .66), (cab[0], .8 if sport else .92), (cab[3], .86 if sport else .95), (b - .1, .84 if sport else .92), (b, .6), (b - .03, .3)], -w / 2 + .01, w / 2 - .01, "Tint", .06, taper=.05, y0=.5)
    for z in (f + .78, b - .78): carve(body, 0, .33, z, .38, w * 1.2)
    prism([(cab[0], .78), (cab[1], h - .04), (cab[2], h - .04), (cab[3], .82)], -w * .41, w * .41, "Window", .05, taper=.16, y0=.8); prism([(cab[1] + .03, h - .07), (cab[1] + .1, h), (cab[2] - .1, h), (cab[2] - .03, h - .07)], -w * .37, w * .37, "Tint", .02)
    for s in (-1, 1):
        [wheel(s * (w / 2 - .1), .33, z, .33, .22) for z in (f + .78, b - .78)]; box(s * w * .34, .52, f + .06, .38, .1, .14, "Glow", .03); box(s * w * .32, .66, b - .04, .42, .09, .06, "Tail", .02); box(s * (w * .5 + .02), .86, cab[0] + .35, .14, .11, .1, "Tint", .03)
        if l > 6: [box(s * w * .468, .86, z, .02, .02, .02, "Dark", 0) for z in (0,)]
    box(0, .3, f + .02, w * .55, .16, .05, "Dark", .02); box(0, .28, b - .02, w * .7, .1, .05, "Dark", .02)
    if sport: box(0, .98, b - .22, w * .86, .035, .26, "Tint", .015); [box(s * w * .3, .84, b - .22, .04, .15, .16, "Dark", .01) for s in (-1, 1)]; [box(s * .2, .8, f + .9, .16, .012, 1.0, "Light", .004) for s in (-1, 1)]
def sports_car(): coupe(4.4, 1.9, 1.2, (-.75, .05, .7, 1.55), True)
def limousine(): coupe(7.4, 1.85, 1.45, (-2.0, -1.3, 2.5, 3.1), False); [box(s * .83, .92, z, .06, .4, .07, "Tint", .01) for s in (-1, 1) for z in (-.6, .7, 1.9)]
def jeep():
    box(0, .45, .1, 1.75, .55, 3.7, bevel=.05); box(0, .95, -1.15, 1.5, .14, 1.2, bevel=.04); box(0, .4, -1.95, 1.9, .2, .16, "Dark", .03); box(0, .4, 1.98, 1.9, .2, .14, "Dark", .03); box(0, 1.0, .75, 1.62, .06, 1.9, "Dark", .02)
    for s in (-1, 1): [wheel(s * .82, .42, z, .42, .28) for z in (-1.2, 1.25)]; box(s * .8, .84, -1.2, .34, .08, 1.1, "Dark", .03); box(s * .8, .84, 1.25, .34, .08, 1.1, "Dark", .03); lying(s * .55, .75, -1.77, .13, .06, "Glow", 'Z', 16); box(s * .72, .8, 1.98, .14, .2, .05, "Tail", .01); [tube(s * .74, 1.0, a, s * .72, 1.85, b, .04, "Dark", 8) for a, b in ((-.5, -.25), (.55, .5), (1.75, 1.65))]; tube(s * .72, 1.85, -.25, s * .72, 1.85, 1.65, .04, "Dark", 8); box(s * .36, 1.0, .1, .5, .5, .5, "Trunk", .05); box(s * .36, 1.3, .32, .5, .45, .1, "Trunk", .04)
    [tube(-.72, 1.85, z, .72, 1.85, z, .04, "Dark", 8) for z in (-.25, .5, 1.65)]; slanted(0, 1.42, -.38, 1.42, .75, .03, "Window", .28, .005); [box(-.35 + i * .117, .62, -1.77, .06, .28, .03, "Dark", .01) for i in range(7)]; lying(0, 1.0, 2.05, .36, .2, "Rubber", 'Z', 24, .04)

# A glass tower: the same three pieces as the brick building, for the tall ones.
def tower_ground():
    box(0, 0, 0, 5.7, 3.4, 5.7, "Dark", .01); [box(s * 2.86, .1, 0, .06, 3.0, 5.5, "Window", 0) for s in (-1, 1)]; [box(0, .1, s * 2.86, 5.5, 3.0, .06, "Window", 0) for s in (-1, 1)]; box(0, 3.1, 0, 6, .3, 6, "Tint", .02); [box(x, 0, z, .22, 3.2, .22, "Tint", .02) for x in (-2.85, -.95, .95, 2.85) for z in (-2.85, 2.85)]; [box(x, 0, z, .22, 3.2, .22, "Tint", .02) for x in (-2.85, 2.85) for z in (-.95, .95)]
    box(0, 2.5, -2.95, 2.4, .14, .1, "Light", .02); box(0, .05, -2.9, 1.6, 2.4, .06, "Glow", 0)
def tower_floor():
    box(0, 0, 0, 5.72, 2.8, 5.72, "Window", 0); box(0, 0, 0, 5.86, .34, 5.86, "Tint", 0)
    for i in range(5): x = -2.9 + i * 1.45; [box(x, 0, s * 2.92, .09, 2.8, .1, "Metal", 0) for s in (-1, 1)]; [box(s * 2.92, 0, x, .1, 2.8, .09, "Metal", 0) for s in (-1, 1)]
    [box(x, 0, z, .3, 2.8, .3, "Tint", 0) for x in (-2.85, 2.85) for z in (-2.85, 2.85)]
def tower_roof(): box(0, 0, 0, 6, .4, 6, "Tint", .02); box(0, .35, 0, 5.5, .06, 5.5, "Dark", 0); box(.9, .4, .8, 2, .4, 1.6, "Metal", .02); box(-1.4, .4, -1, 1.2, .3, 1.2, "Metal", .02)

SIZE.update({"coffee shop": (7.8, 5, 6.8), "castle": (18, 16.5, 18), "castle wall": (6, 5, 1.6), "treasure chest": (.95, .8, .75), "pirate ship": (6.8, 14, 20.5), "metro station": (5.6, 3.8, 7.8), "station": (20.6, 9.2, 10.4), "clock tower": (4.6, 20, 4.6), "bike rack": (2.4, .8, .6), "swimming pool": (12, 1, 7), "sports car": (1.9, 1.2, 4.4)})
SIZE.update(dict(mountain=(40, 22, 40), hill=(50, 6, 50), volcano=(30, 14, 30), waterfall=(13, 9.4, 10), cave=(8, 4.6, 7), cactus=(1.1, 2.5, .5), log=(2.4, .9, .56), stump=(1.1, .52, 1.1), reeds=(.9, 1.3, .9), crystal=(1.7, 2.2, 1.6), sunflower=(.5, 1.85, .2), iceberg=(9, 4.6, 7),
    watchtower=(4.4, 13, 4.4), cottage=(6.2, 5, 5.4), temple=(10, 7.8, 14), pagoda=(8, 13.4, 8.6), igloo=(4.2, 2.2, 5.2), ruins=(7.8, 4.5, 5.8), arch=(8.4, 7.9, 3.2), obelisk=(2, 9, 2), stonehenge=(12.4, 4, 12.4), cannon=(1.15, 1.15, 2.7), catapult=(2.2, 2.9, 3.6), dragon=(9, 4.8, 9), knight=(1, 1.95, .7),
    stadium=(61, 14.4, 50), factory=(16.4, 11.6, 11.6), warehouse=(14, 7.2, 18), crane=(19.4, 23, 3.4), greenhouse=(5, 3.4, 8), tram=(2.46, 3.42, 14), limousine=(1.95, 1.45, 7.4), jeep=(1.95, 1.9, 4.2), carousel=(7.8, 3.6, 7.8),
    tower_ground=(6, 3.4, 6), tower_floor=(6, 2.8, 6), tower_roof=(6, .8, 6)))
# Turning parts keep their own size and centre, so they are not fitted to a box.
for k in ("ferris wheel", "ferris_wheel_spin", "ferris_wheel_cabin", "carousel_spin"): SIZE[k] = None
