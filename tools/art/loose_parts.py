"""The hair, the jacket's hem and the trouser legs of a street rider, which the game lets swing.

They hang on bones of their own, named Loose_*. A point follows one by how far it is from where the
hair or the cloth is held, so roots, collars and cuffs stay put. Places are in metres, in Blender's
axes: a rider faces -Y with the left hand towards +X.
"""
import numpy as np

MOST_BONES = 4
# How much of a point its loose bone may take at the very tip.
MOST_HAIR, MOST_HEM, MOST_TROUSER = 0.85, 0.9, 0.55
# Hair closer to the middle of the skull than the first is held, and past the second it is free.
SCALP, TIP = 0.115, 0.165
HEM_REACH = 0.26
# Below the hem by more than this, the jacket's colour is on something else.
HEM_SLACK = 0.05
HEM_BONES = ("Spine", "Hips", "UpLeg")
SIDES = (("Left", 1), ("Right", -1))
# A coat to the knees: it follows its own weights above the first height over the hips, and the legs
# under it below the second. Its tail swings a little, and its front hardly, or knees come through.
COAT_FROM, COAT_TO = 0.09, -0.08
MOST_TAIL, MOST_FRONT = 0.25, 0.06
NEAR, NEAREST = 0.04, 40


def bones(joints, hem):
    """Each loose bone's parent, head and tail."""
    skull = middle_of_skull(joints)
    back, up = np.array((0, 1.0, 0)), np.array((0, 0, 1.0))
    made = {
        "Loose_HairTop": ("Head", skull, skull + 0.2 * up),
        "Loose_HairBack": ("Head", skull + 0.06 * back, skull + 0.2 * back - 0.14 * up),
    }
    chest = joints["Spine2"]
    top = hem + HEM_REACH
    made["Loose_HemBack"] = ("Spine2", np.array((0, chest[1] + 0.12, top)), np.array((0, chest[1] + 0.12, hem)))
    for side, way in SIDES:
        out = np.array((way * 1.0, 0, 0))
        made[f"Loose_Hair{side}"] = ("Head", skull + 0.04 * out, skull + 0.18 * out - 0.08 * up)
        made[f"Loose_Hem{side}"] = ("Spine2", np.array((way * 0.14, chest[1] - 0.08, top)),
                                    np.array((way * 0.14, chest[1] - 0.08, hem)))
        made[f"Loose_Trouser{side}"] = (f"{side}Leg", joints[f"{side}Leg"], joints[f"{side}Foot"])
    return made


def middle_of_skull(joints):
    # The top joint is over the hair, and the face is well in front of the neck.
    return joints["Head"] * 0.45 + joints["HeadTop_End"] * 0.55 + np.array((0, -0.01, 0))


def loosen(points, materials, weights, joints, hem, swing=1, coat=()):
    """
    The weights again, with the loose bones' share taken from the others. Swing is how freely the
    jacket's hem hangs, and coat what a coat to the knees and its lining are made of.
    """
    skull = middle_of_skull(joints)
    legs = [i for i, m in enumerate(materials) if m == "trousers" and points[i][2] > joints["LeftLeg"][2] - 0.1]
    places = np.array([points[i] for i in legs])
    result = []
    for point, material, own in zip(points, materials, weights):
        if material in coat and not on_an_arm(own):
            down = ramp((joints["Hips"][2] + COAT_FROM - point[2]) / (COAT_FROM - COAT_TO))
            if down > 0:
                own = mixed(own, under(point, places, [weights[i] for i in legs]), down)
            loose = tail(point, joints) if down > 0 else {}
        elif material == "hair":
            loose = hair(point - skull)
        elif material != "skin" and point[2] < joints["LeftLeg"][2]:
            # Straps and shadows too: whatever is on a trouser leg goes with it.
            loose = trousers(point, own, joints)
        elif material == "jacket" and point[2] >= hem - HEM_SLACK:
            own = mixed(own, off_the_legs(own), swing) if swing < 1 else off_the_legs(own)
            loose = {bone: share * swing for bone, share in jacket(point, own, joints, hem).items()}
        else:
            loose = {}
        result.append(shared(own, {bone: share for bone, share in loose.items() if share > 0.01}))
    return result


def hair(out):
    far = np.linalg.norm(out)
    # The parts share a tip by how much it points their way.
    ways = {"Loose_HairTop": max(out[2], 0), "Loose_HairBack": max(out[1], 0) + max(-out[2], 0) * (out[1] > 0),
            "Loose_HairLeft": max(out[0], 0), "Loose_HairRight": max(-out[0], 0)}
    total = sum(way * way for way in ways.values())
    if total == 0:
        return {}
    share = MOST_HAIR * ramp((far - SCALP) / (TIP - SCALP))
    # Two at most, so that the head keeps its own.
    strongest = sorted(ways, key=ways.get)[-2:]
    total = sum(ways[bone] ** 2 for bone in strongest)
    return {bone: share * ways[bone] ** 2 / total for bone in strongest}


def jacket(point, own, joints, hem):
    held = sum(weight for bone, weight in own.items() if any(part in bone for part in HEM_BONES))
    share = MOST_HEM * held * ramp((hem + HEM_REACH - point[2]) / HEM_REACH)
    front, side = round_the_body(point, joints)
    return {"Loose_HemBack": share * (1 - front), f"Loose_Hem{side}": share * front}


def round_the_body(point, joints):
    """From 0 at the middle of the back to 1 at the open front, and which side that is."""
    return ramp((joints["Spine2"][1] + 0.10 - point[1]) / 0.14), "Left" if point[0] > 0 else "Right"


def tail(point, joints):
    front, side = round_the_body(point, joints)
    down = ramp((joints["Hips"][2] - point[2]) / (joints["Hips"][2] - joints["LeftLeg"][2]))
    return {"Loose_HemBack": MOST_TAIL * down * (1 - front), f"Loose_Hem{side}": MOST_FRONT * down * front}


def on_an_arm(own):
    return sum(weight for bone, weight in own.items() if "Arm" in bone or "Hand" in bone) > 0.5


def under(point, places, weights):
    """What the legs near a point of a coat follow, but for the knee: cloth hangs straight past it."""
    far = np.sum((places - point) ** 2, axis=1)
    found = {}
    for i in np.argsort(far)[:NEAREST]:
        for bone, weight in weights[i].items():
            bone = bone.replace("Foot", "UpLeg") if bone.endswith("Foot") else bone
            bone = bone if "UpLeg" in bone else bone.replace("Leg", "UpLeg")
            found[bone] = found.get(bone, 0) + weight / (far[i] + NEAR * NEAR)
    total = sum(found.values())
    return {bone: weight / total for bone, weight in found.items()}


def mixed(first, second, share):
    both = {bone: first.get(bone, 0) * (1 - share) + second.get(bone, 0) * share for bone in {*first, *second}}
    strongest = sorted(((b, w) for b, w in both.items() if w > 0.01), key=lambda pair: (-pair[1], pair[0]))[:MOST_BONES]
    total = sum(weight for _, weight in strongest)
    return {bone: weight / total for bone, weight in strongest}


def off_the_legs(own):
    """A jacket hangs from the body: a bent leg would tear its edge."""
    legs = sum(weight for bone, weight in own.items() if "UpLeg" in bone)
    if legs == 0:
        return own
    rest = {bone: weight for bone, weight in own.items() if "UpLeg" not in bone}
    return {**rest, "Hips": rest.get("Hips", 0) + legs}


def trousers(point, own, joints):
    side = "Left" if point[0] > 0 else "Right"
    knee, ankle = joints[f"{side}Leg"], joints[f"{side}Foot"]
    down = np.clip((knee[2] - point[2]) / (knee[2] - ankle[2]), 0, 1)
    held = sum(weight for bone, weight in own.items() if bone.endswith(f"{side}Leg"))
    # Held at the knee and at the cuff.
    return {f"Loose_Trouser{side}": MOST_TROUSER * held * ramp(2.2 * min(down, 1 - down))}


def ramp(x):
    x = min(max(x, 0), 1)
    return x * x * (3 - 2 * x)


def shared(own, loose):
    if not loose:
        return own
    taken = sum(loose.values())
    kept = sorted(own.items(), key=lambda pair: -pair[1])[:MOST_BONES - len(loose)]
    total = sum(weight for _, weight in kept)
    return {**{bone: weight / total * (1 - taken) for bone, weight in kept}, **loose}


def materials(colours, weights, palette):
    """What each point is made of: the nearest of the outfit's colours. Hair is only on a head."""
    names, wanted = [], []
    for name, shades in palette.items():
        for shade in shades:
            names.append(name)
            wanted.append([int(shade[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    apart = np.linalg.norm(np.asarray(colours)[:, None] - np.array(wanted)[None], axis=2)
    for column, name in enumerate(names):
        if name == "hair":
            apart[[own.get("Head", 0) < 0.5 for own in weights], column] = np.inf
    return [names[i] for i in apart.argmin(axis=1)]
