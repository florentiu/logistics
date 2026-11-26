#!/usr/bin/env python3
"""Hărțile scenei 3D a depozitului, refăcute din fotografiile CC0 de pe ambientCG și Poly Haven.

Scrie în src/Logistics.Web/Assets/three/warehouse/textures/ (le citește core/surfaces.js):
  <nume>-color.webp   albedo-ul, calibrat la materialul real (media dată, variația păstrată), sRGB;
                      la vopsea, doar variația nuanței, în gri: culoarea e a piesei
  <nume>-normal.webp  relieful (convenția OpenGL, ca three.js)
  <nume>-orm.webp     R = ocluzia, G = rugozitatea (calibrată la materialul real), B = metalul
  <nume>-ao.webp      doar ocluzia (tavanul)
Fiecare hartă se micșorează cât se repetă fără margini. Rosturile betonului și zgârieturile vopselei
sunt desenate aici, la fel la fiecare rulare.

Rulare (Python 3.11+, cu numpy și Pillow din requirements.txt, lângă acest fișier):
  python3 scripts/textures/build.py            # descarcă sursele (o dată) și scrie hărțile
  python3 scripts/textures/build.py --check    # le reface în altă parte și le compară cu cele din repo
  python3 scripts/textures/build.py --only concrete,paint
"""

import argparse
import io
import sys
import tempfile
import urllib.error
import urllib.request
import zipfile
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "src/Logistics.Web/Assets/three/warehouse/textures"
CACHE = Path(tempfile.gettempdir()) / "logistics-texture-sources"
USER_AGENT = "logistics-texture-build"


@dataclass(frozen=True)
class Texture:
    name: str  # prefixul fișierelor
    source: str  # „ambientcg:<id>” sau „polyhaven:<id>”
    size: int  # px pe latură
    maps: tuple  # ce iese: "color", "normal", "orm", "ao"
    color: tuple | None = None  # media albedo-ului real, sRGB 0–255 pe canal
    variation: tuple | None = None  # vopseaua: (media, abaterea) nuanței, liniare
    rough: float | None = None  # media rugozității reale (fără: cea din scanare)
    ao: bool = False  # ocluzia scanării în R-ul hărții orm (altfel 1)
    metal: bool = False  # metalul scanării în B-ul hărții orm (altfel 0)
    joints: bool = False  # rosturile tăiate pe marginea texturii
    scratches: int = 0  # câte zgârieturi fine


TEXTURES = [
    # pardoseala: beton elicopterizat și sigilat, folosit (albedo ~0,3, luciu slab), cu rosturile
    # tăiate pe marginea plăcii (o textură = o placă, între rosturi)
    Texture("concrete", "ambientcg:Concrete042A", 1024, ("color", "normal", "orm"), color=(150, 148, 144), rough=0.6, ao=True, joints=True),
    # vopsea în câmp electrostatic, semilucioasă, dielectric: variația nuanței ±6 % în jurul a 0,94
    Texture("paint", "ambientcg:Metal029", 512, ("color", "orm"), variation=(0.94, 0.06), rough=0.34, scratches=35),
    # soclul pereților: beton prefabricat
    Texture("plinth", "ambientcg:Concrete034", 512, ("color", "normal", "orm"), color=(172, 172, 170), rough=0.85),
    # carton ondulat kraft
    Texture("cardboard", "ambientcg:Cardboard002", 512, ("color", "normal", "orm"), color=(194, 158, 112), rough=0.75),
    # scândurile paletului EUR: molid geluit brut, puțin folosit
    Texture("pallet-wood", "ambientcg:Wood046", 512, ("color", "normal", "orm"), color=(190, 163, 126), rough=0.78),
    # calupurile paletului: așchii de lemn presate
    Texture("pallet-block", "ambientcg:Chipboard005", 512, ("color", "normal", "orm"), color=(196, 164, 120)),
    # nivelatorul rampei: tablă striată de oțel (albedo ~0,5, cât al oțelului)
    Texture("tread-plate", "ambientcg:DiamondPlate001", 512, ("color", "normal", "orm"), color=(186, 190, 192), metal=True),
    # tampoanele, roțile, banda
    Texture("rubber", "ambientcg:Rubber004", 512, ("color", "normal", "orm"), color=(40, 40, 42), rough=0.75),
    # plasticul: doar rugozitatea (culoarea e a piesei)
    Texture("plastic", "ambientcg:Plastic013A", 512, ("orm",)),
    # nervurile tablei: pereții (panouri sandwich) și tavanul, cu umbra din adânciturile profilului
    Texture("wall-panel", "polyhaven:box_profile_metal_sheet", 512, ("normal",)),
    Texture("ceiling", "polyhaven:box_profile_metal_sheet", 512, ("ao",)),
    # corpul lămpilor, rolele benzii: aluminiu
    Texture("lamp-housing", "ambientcg:Metal050B", 512, ("normal",)),
]

# fișierele unei surse, după hartă (ambientCG, apoi Poly Haven)
SOURCE_FILES = {
    "color": ("Color.jpg", "diff.jpg"),
    "normal": ("NormalGL.jpg", "nor_gl.jpg"),
    "rough": ("Roughness.jpg", "rough.jpg"),
    "ao": ("AmbientOcclusion.jpg", "ao.jpg"),
    "metal": ("Metalness.jpg",),
}


# ---------- sursele ----------

def download(url):
    request = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.read()


def fetch(source, cache):
    """Hărțile de 1K ale sursei, în cache (descărcate o singură dată)."""
    site, asset = source.split(":")
    folder = cache / f"{site}-{asset}"
    if folder.is_dir() and any(folder.iterdir()):
        return folder
    folder.mkdir(parents=True, exist_ok=True)
    if site == "ambientcg":
        archive = zipfile.ZipFile(io.BytesIO(download(f"https://ambientcg.com/get?file={asset}_1K-JPG.zip")))
        for name in archive.namelist():
            # doar imaginile de la rădăcina arhivei, cu numele hărții (…_Color.jpg → Color.jpg)
            if "/" not in name and name.lower().endswith(".jpg"):
                (folder / name.split("_")[-1]).write_bytes(archive.read(name))
    elif site == "polyhaven":
        for kind in ("diff", "nor_gl", "rough", "ao"):
            url = f"https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/{asset}/{asset}_{kind}_1k.jpg"
            try:
                (folder / f"{kind}.jpg").write_bytes(download(url))
            except urllib.error.HTTPError:
                pass  # nu orice material are toate hărțile
    else:
        raise ValueError(f"Sursă necunoscută: {source}")
    return folder


def load(folder, kind, mode="RGB"):
    for name in SOURCE_FILES[kind]:
        path = folder / name
        if path.exists():
            return Image.open(path).convert(mode)
    raise FileNotFoundError(f"{folder.name}: lipsește harta {kind}")


# ---------- prelucrarea ----------

def srgb_to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def linear_to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def to_image(array):
    return Image.fromarray(np.clip(array + 0.5, 0, 255).astype(np.uint8))


def tile_resize(image, size):
    """Micșorată la size × size fără să-și strice marginile: vecinii ei, la filtrare, sunt ea însăși."""
    if image.size == (size, size):
        return image
    w, h = image.size
    tiled = Image.new(image.mode, (w * 3, h * 3))
    for i in range(3):
        for j in range(3):
            tiled.paste(image, (i * w, j * h))
    return tiled.resize((size * 3, size * 3), Image.LANCZOS).crop((size, size, size * 2, size * 2))


def calibrated(image, target):
    """Albedo-ul cu media dată (sRGB 0–255 pe canal), scalat în spațiul liniar: variația rămâne."""
    a = srgb_to_linear(np.asarray(image, dtype=np.float64) / 255)
    goal = srgb_to_linear(np.array(target, dtype=np.float64) / 255)
    return to_image(linear_to_srgb(a * (goal / a.reshape(-1, 3).mean(0))) * 255)


def variation(image, mean, spread):
    """Variația unei vopsele, în gri: luminozitatea scanării, adusă la media `mean` ± `spread` (liniar)."""
    a = srgb_to_linear(np.asarray(image, dtype=np.float64) / 255).mean(axis=2)
    z = np.clip((a - a.mean()) / (a.std() + 1e-9), -2.5, 2.5) / 2.5
    grey = linear_to_srgb(np.clip(mean + spread * z, 0, 1)) * 255
    return to_image(np.stack([grey] * 3, axis=2))


def orm(folder, texture):
    """Ocluzia (R), rugozitatea (G, calibrată la media reală) și metalul (B), într-o imagine."""
    size = texture.size
    rough = tile_resize(load(folder, "rough", "L"), size)
    if texture.rough is not None:
        g = np.asarray(rough, dtype=np.float64) / 255
        rough = to_image(np.clip(g * (texture.rough / g.mean()), 0, 1) * 255)
    ao = tile_resize(load(folder, "ao", "L"), size) if texture.ao else Image.new("L", (size, size), 255)
    metal = tile_resize(load(folder, "metal", "L"), size) if texture.metal else Image.new("L", (size, size), 0)
    return Image.merge("RGB", (ao, rough, metal))


def saw_cut(color, normal, orm_map, width=1.6):
    """Rostul tăiat al plăcii pe marginile texturii: mai închis, mai aspru (praful din el), cu
    marginile adâncite spre el în relief. width: lățimea, în pixeli."""
    color, normal, orm_map = (np.asarray(i, dtype=np.float64) for i in (color, normal, orm_map))
    n = color.shape[0]
    distance = np.minimum(np.arange(n), n - np.arange(n)) + 0.5  # până la margine, pe o axă
    weight = np.clip(1 - distance / width, 0, 1)
    w = np.maximum(weight[None, :], weight[:, None])[..., None]
    color = color * (1 - 0.5 * w)
    orm_map = orm_map.copy()
    orm_map[..., 1] = np.clip(orm_map[..., 1] + 70 * w[..., 0], 0, 255)
    side = np.where(np.arange(n) < n / 2, 1.0, -1.0)
    vectors = normal / 127.5 - 1
    vectors[..., 0] += (weight * side)[None, :] * 0.6
    vectors[..., 1] -= (weight * side)[:, None] * 0.6
    vectors /= np.linalg.norm(vectors, axis=2, keepdims=True)
    return to_image(color), to_image((vectors + 1) * 127.5), to_image(orm_map)


def scratch(color, orm_map, count, seed=7):
    """Zgârieturi fine în vopsea (de la paleți și furci): linii scurte, mai ales orizontale, mai
    aspre și puțin mai închise (praful prins în ele)."""
    rng = np.random.default_rng(seed)
    c = np.asarray(color, dtype=np.float64).copy()
    r = np.asarray(orm_map, dtype=np.float64).copy()
    n = c.shape[0]
    for _ in range(count):
        x0, y0 = rng.uniform(0, n, 2)
        angle = rng.normal(0, 0.12) + (np.pi / 2 if rng.random() < 0.2 else 0)
        length = rng.uniform(0.03, 0.14) * n
        depth = rng.uniform(0.3, 1)
        for t in np.linspace(0, 1, int(length * 2)):
            x = int(x0 + np.cos(angle) * length * t) % n
            y = int(y0 + np.sin(angle) * length * t) % n
            c[y, x] *= 1 - 0.08 * depth
            r[y, x, 1] = min(255, r[y, x, 1] + 90 * depth)
    return to_image(c), to_image(r)


def build(texture, folder):
    """Hărțile unei texturi, după rețeta ei: {"color": Image, …}."""
    size = texture.size
    maps = {}
    if "color" in texture.maps:
        source = tile_resize(load(folder, "color"), size)
        maps["color"] = variation(source, *texture.variation) if texture.variation else calibrated(source, texture.color)
    if "normal" in texture.maps:
        maps["normal"] = tile_resize(load(folder, "normal"), size)
    if "orm" in texture.maps:
        maps["orm"] = orm(folder, texture)
    if "ao" in texture.maps:
        maps["ao"] = tile_resize(load(folder, "ao", "L"), size).convert("RGB")
    if texture.joints:
        maps["color"], maps["normal"], maps["orm"] = saw_cut(maps["color"], maps["normal"], maps["orm"])
    if texture.scratches:
        maps["color"], maps["orm"] = scratch(maps["color"], maps["orm"], texture.scratches)
    return maps


def save(image, path, kind):
    image.save(path, "WEBP", quality=84 if kind == "color" else 90, method=6)


# ---------- rularea ----------

def main():
    parser = argparse.ArgumentParser(description="Reface hărțile scenei 3D a depozitului din sursele CC0.")
    parser.add_argument("--only", help="doar texturile date (nume, despărțite prin virgulă)")
    parser.add_argument("--sources", type=Path, default=CACHE, help=f"unde se descarcă sursele (implicit {CACHE})")
    parser.add_argument("--check", action="store_true", help="le reface în altă parte și le compară cu cele din repo")
    args = parser.parse_args()

    chosen = [t for t in TEXTURES if not args.only or t.name in args.only.split(",")]
    if not chosen:
        sys.exit(f"Nicio textură cu numele {args.only}")
    target = Path(tempfile.mkdtemp(prefix="textures-")) if args.check else OUT
    different = []
    for texture in chosen:
        for kind, image in build(texture, fetch(texture.source, args.sources)).items():
            path = target / f"{texture.name}-{kind}.webp"
            save(image, path, kind)
            if args.check:
                repo = np.asarray(Image.open(OUT / path.name).convert("RGB"), dtype=np.float64)
                made = np.asarray(Image.open(path).convert("RGB"), dtype=np.float64)
                gap = np.abs(repo - made).mean() if repo.shape == made.shape else float("inf")
                print(f"{path.name}: diferență medie {gap:.2f}")
                if gap > 1:
                    different.append(path.name)
            else:
                print(f"{path.name}: {image.size[0]} px, {path.stat().st_size // 1024} KB")
    if different:
        sys.exit(f"Diferă de cele din repo: {', '.join(different)}")


if __name__ == "__main__":
    main()
