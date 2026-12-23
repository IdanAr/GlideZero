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


def loosen(points, materials, weights, joints, hem):
    """The weights again, with the loose bones' share taken from the others."""
    skull = middle_of_skull(joints)
    result = []
    for point, material, own in zip(points, materials, weights):
        if material == "hair":
            loose = hair(point - skull)
        elif material != "skin" and point[2] < joints["LeftLeg"][2]:
            # Straps and shadows too: whatever is on a trouser leg goes with it.
            loose = trousers(point, own, joints)
        elif material == "jacket":
            if point[2] >= hem - HEM_SLACK:
                own = off_the_legs(own)
            loose = jacket(point, own, joints, hem)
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
    if point[2] < hem - HEM_SLACK:
        return {}
    share = MOST_HEM * held * ramp((hem + HEM_REACH - point[2]) / HEM_REACH)
    # From the middle of the back round to the open front.
    front = ramp((joints["Spine2"][1] + 0.10 - point[1]) / 0.14)
    side = "Left" if point[0] > 0 else "Right"
    return {"Loose_HemBack": share * (1 - front), f"Loose_Hem{side}": share * front}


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
