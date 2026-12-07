#!/usr/bin/env python3
"""Builds the bundled masterpiece catalogue from Wikidata (CC0 metadata, Commons images).

The live Wikidata endpoint times out on "all famous paintings", so the catalogue is built offline,
a few painters per query, and shipped as JSON with the app (Sources/WallCore/Resources/masterpieces.json).

    python3 scripts/build-catalog.py            # rebuild
    python3 scripts/build-catalog.py --only "Katsushika Hokusai; Utagawa Hiroshige"   # rebuild these painters, keep the rest
Each painter contributes their best-known paintings (most Wikipedia language links first).
"""
import json, re, sys, time, urllib.error, urllib.parse, urllib.request
from pathlib import Path

UA = "EnWallPaper/0.1 (personal macOS wallpaper app)"
OUT = Path(__file__).resolve().parent.parent / "Sources/WallCore/Resources/masterpieces.json"
PER_ARTIST = 28
# A painter's signature works are kept beyond PER_ARTIST: anything this widely known (Wikipedia language links).
MUST_SL = 15
PREFIXES = """PREFIX wd: <http://www.wikidata.org/entity/>
PREFIX wdt: <http://www.wikidata.org/prop/direct/>
PREFIX wikibase: <http://wikiba.se/ontology#>
PREFIX rdfs: <http://www.w3.org/2000/01/rdf-schema#>
"""
# QLever's public Wikidata mirror: the Wikimedia query service (WDQS) was rate-limited to 1 request/minute
# during an outage when this was written, and it times out on large queries anyway.
ENDPOINT = "https://qlever.dev/api/wikidata?"


PAINTERS = """
Giotto; Jan van Eyck; Fra Angelico; Piero della Francesca; Sandro Botticelli; Leonardo da Vinci; Hieronymus Bosch;
Albrecht Dürer; Raphael; Michelangelo; Titian; Giorgione; Lucas Cranach the Elder; Hans Holbein the Younger;
Pieter Bruegel the Elder; El Greco; Tintoretto; Paolo Veronese; Caravaggio; Peter Paul Rubens; Artemisia Gentileschi;
Diego Velázquez; Rembrandt; Frans Hals; Johannes Vermeer; Anthony van Dyck; Nicolas Poussin; Claude Lorrain;
Jan Steen; Pieter de Hooch; Jacob van Ruisdael; Canaletto; Giovanni Battista Tiepolo; Jean-Antoine Watteau;
François Boucher; Jean-Honoré Fragonard; Jean-Baptiste-Siméon Chardin; Thomas Gainsborough; Joshua Reynolds;
Francisco Goya; Jacques-Louis David; Jean-Auguste-Dominique Ingres; Élisabeth Vigée Le Brun;
Caspar David Friedrich; J. M. W. Turner; John Constable; Eugène Delacroix; Théodore Géricault; Ivan Aivazovsky;
Jean-François Millet; Gustave Courbet; Camille Corot; Édouard Manet; Claude Monet; Pierre-Auguste Renoir;
Edgar Degas; Camille Pissarro; Alfred Sisley; Berthe Morisot; Mary Cassatt; Gustave Caillebotte;
Paul Cézanne; Vincent van Gogh; Paul Gauguin; Georges Seurat; Paul Signac; Henri de Toulouse-Lautrec;
Henri Rousseau; James McNeill Whistler; John Singer Sargent; Winslow Homer; Ilya Repin; Ivan Shishkin;
Arkhip Kuindzhi; Isaac Levitan; Dante Gabriel Rossetti; John Everett Millais; John William Waterhouse;
Gustave Moreau; Odilon Redon; Arnold Böcklin; Gustav Klimt; Egon Schiele; Alphonse Mucha; Edvard Munch;
Henri Matisse; André Derain; Pablo Picasso; Georges Braque; Wassily Kandinsky; Franz Marc; Paul Klee;
Piet Mondrian; Kazimir Malevich; Amedeo Modigliani; Marc Chagall; Joan Miró; Giorgio de Chirico;
René Magritte; Salvador Dalí; Edward Hopper; Grant Wood;  Tamara de Lempicka;
Katsushika Hokusai; Utagawa Hiroshige; Kitagawa Utamaro; Hasui Kawase; Ito Jakuchu; Ogata Kōrin;
Xu Beihong; Qi Baishi; Zhang Daqian; Hilma af Klint; Vilhelm Hammershøi; Joaquín Sorolla; Anders Zorn;
Carl Larsson; Akseli Gallen-Kallela; Albert Bierstadt; Thomas Cole; Frederic Edwin Church; Ivan Kramskoi
"""

# The names Chinese readers know (梵高, not 文森特·威廉·梵高); Wikidata has no zh-hans label for ~40 of these painters.
PAINTER_ZH = dict(p.strip().split("=") for p in """Giotto=乔托; Jan van Eyck=扬·凡·艾克; Fra Angelico=安杰利科; Piero della Francesca=皮耶罗·德拉·弗朗切斯卡; Sandro Botticelli=波提切利; Leonardo da Vinci=达·芬奇; Hieronymus Bosch=博斯;
Albrecht Dürer=丢勒; Raphael=拉斐尔; Michelangelo=米开朗基罗; Titian=提香; Giorgione=乔尔乔内; Lucas Cranach the Elder=老克拉纳赫; Hans Holbein the Younger=小荷尔拜因;
Pieter Bruegel the Elder=老勃鲁盖尔; El Greco=埃尔·格列柯; Tintoretto=丁托列托; Paolo Veronese=委罗内塞; Caravaggio=卡拉瓦乔; Peter Paul Rubens=鲁本斯; Artemisia Gentileschi=真蒂莱斯基;
Diego Velázquez=委拉斯开兹; Rembrandt=伦勃朗; Frans Hals=哈尔斯; Johannes Vermeer=维米尔; Anthony van Dyck=凡·戴克; Nicolas Poussin=普桑; Claude Lorrain=克洛德·洛兰;
Jan Steen=扬·斯特恩; Pieter de Hooch=德·霍赫; Jacob van Ruisdael=雷斯达尔; Canaletto=卡纳莱托; Giovanni Battista Tiepolo=提埃波罗; Jean-Antoine Watteau=华托;
François Boucher=布歇; Jean-Honoré Fragonard=弗拉戈纳尔; Jean-Baptiste-Siméon Chardin=夏尔丹; Thomas Gainsborough=庚斯博罗; Joshua Reynolds=雷诺兹;
Francisco Goya=戈雅; Jacques-Louis David=大卫; Jean-Auguste-Dominique Ingres=安格尔; Élisabeth Vigée Le Brun=维热-勒布伦;
Caspar David Friedrich=弗里德里希; J. M. W. Turner=透纳; John Constable=康斯太勃尔; Eugène Delacroix=德拉克洛瓦; Théodore Géricault=籍里柯; Ivan Aivazovsky=艾瓦佐夫斯基;
Jean-François Millet=米勒; Gustave Courbet=库尔贝; Camille Corot=柯罗; Édouard Manet=马奈; Claude Monet=莫奈; Pierre-Auguste Renoir=雷诺阿;
Edgar Degas=德加; Camille Pissarro=毕沙罗; Alfred Sisley=西斯莱; Berthe Morisot=莫里索; Mary Cassatt=卡萨特; Gustave Caillebotte=卡耶博特;
Paul Cézanne=塞尚; Vincent van Gogh=梵高; Paul Gauguin=高更; Georges Seurat=修拉; Paul Signac=西涅克; Henri de Toulouse-Lautrec=劳特累克;
Henri Rousseau=卢梭; James McNeill Whistler=惠斯勒; John Singer Sargent=萨金特; Winslow Homer=霍默; Ilya Repin=列宾; Ivan Shishkin=希施金;
Arkhip Kuindzhi=库因吉; Isaac Levitan=列维坦; Dante Gabriel Rossetti=罗塞蒂; John Everett Millais=米莱斯; John William Waterhouse=沃特豪斯;
Gustave Moreau=莫罗; Odilon Redon=雷东; Arnold Böcklin=勃克林; Gustav Klimt=克里姆特; Egon Schiele=席勒; Alphonse Mucha=慕夏; Edvard Munch=蒙克;
Henri Matisse=马蒂斯; André Derain=德兰; Pablo Picasso=毕加索; Georges Braque=布拉克; Wassily Kandinsky=康定斯基; Franz Marc=马尔克; Paul Klee=克利;
Piet Mondrian=蒙德里安; Kazimir Malevich=马列维奇; Amedeo Modigliani=莫迪利亚尼; Marc Chagall=夏加尔; Joan Miró=米罗; Giorgio de Chirico=基里科;
René Magritte=马格利特; Salvador Dalí=达利; Edward Hopper=霍普; Grant Wood=格兰特·伍德; Tamara de Lempicka=莱姆皮卡;
Katsushika Hokusai=葛饰北斋; Utagawa Hiroshige=歌川广重; Kitagawa Utamaro=喜多川歌麿; Hasui Kawase=川濑巴水; Ito Jakuchu=伊藤若冲; Ogata Kōrin=尾形光琳;
Xu Beihong=徐悲鸿; Qi Baishi=齐白石; Zhang Daqian=张大千; Hilma af Klint=阿夫·克林特; Vilhelm Hammershøi=哈默修伊; Joaquín Sorolla=索罗拉; Anders Zorn=佐恩;
Carl Larsson=卡尔·拉松; Akseli Gallen-Kallela=加伦-卡勒拉; Albert Bierstadt=比尔施塔特; Thomas Cole=托马斯·科尔; Frederic Edwin Church=丘奇; Ivan Kramskoi=克拉姆斯柯依""".replace("\n", " ").split(";"))


def get(url, tries=6):
    for i in range(tries):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": UA, "Accept": "application/sparql-results+json"})
            with urllib.request.urlopen(req, timeout=90) as r:
                return json.load(r)
        except urllib.error.HTTPError as e:  # rate limit: honour Retry-After
            wait = int(e.headers.get("Retry-After", "0") or 0) or 10 * (i + 1)
            print(f"   retry {i + 1} in {wait}s: {e}", file=sys.stderr)
            time.sleep(wait)
        except Exception as e:  # timeout
            print(f"   retry {i + 1}: {e}", file=sys.stderr)
            time.sleep(10 * (i + 1))
    raise RuntimeError(url)


# Commons cannot make any thumbnail of some huge scans (HTTP 422 "Original too large to thumbnail"; the Google Art
# Project Starry Night is 44567x35291). Files over this many pixels are skipped in favour of the work's other images.
MAX_PIXELS = 1_000_000_000   # 565 MP scans scale fine; the 1.57 GP Starry Night does not
# Works whose only Wikidata image is such a scan, with a smaller copy on Commons checked by hand.
IMAGE_OVERRIDE = {"Q45585": "http://commons.wikimedia.org/wiki/Special:FilePath/VanGogh-starry_night_ballance1.jpg"}

# Wikidata labels are live wiki data and occasionally get vandalised. These two labels contained injected chat text
# on 2026-12-06 while the English Wikipedia sitelinks still had the canonical titles; keep local corrections so a
# rebuild does not reimport the vandalism. Remove them when upstream is fixed.
TITLE_OVERRIDE = {
    "Q311243": "Wanderer above the Sea of Fog",
    "Q26706754": "Portrait of Louis-Auguste Schwiter",
}

# Commons thumbnails that the renderer can rely on. SVG/GIF are not accepted: several series-level Wikidata items use
# them as composite illustrations rather than as one wall-worthy image.
IMAGE_EXTENSIONS = (".jpg", ".jpeg", ".png", ".tif", ".tiff", ".webp")

# Wikidata sometimes stores a century-precision inception as a round year (+1700, +2000). Direct SPARQL values do
# not carry precision, so these values are corrected manually against the painter's lifespan and the museum/catalogue
# date. Entries whose several inception values include a valid one are selected automatically instead.
YEAR_OVERRIDE = {
    "Q102852946": 1602,  # The Taking of Christ: century precision produced 1700; the accepted date is 1602.
    "Q11092366": 1739,   # Morning Coffee: a malformed +0173 value; Boucher's painting is dated 1739.
    "Q3208135": 1899,    # Dance of Life: millennium precision produced 2000; Munch painted it in 1899–1900.
    "Q920041": 1814,     # The Burial of the Sardine: QLever keeps only the century value 1900; the academy dates it 1812–14.
}

# These entries carry only a century/millennium round value incompatible with the painter's lifespan in QLever's
# direct triples (for example +1500 for a painter who died earlier). Rather than display false precision, the year is
# omitted. Keeping the QIDs explicit makes the omission deliberate and makes any new undocumented bad value fail the build.
YEAR_OMIT = {
    "Q567861": "century value 1600 is after Michelangelo's death; exact cataloguing date not imported",
    "Q540488": "century value 1900 is after Courbet's death; exact cataloguing date not imported",
    "Q1747569": "century value 1500 is after Jan van Eyck's death; exact cataloguing date not imported",
    "Q2715152": "century value 1600 is after Raphael's death; exact cataloguing date not imported",
    "Q1886263": "century value 1600 is after Michelangelo's death; exact cataloguing date not imported",
    "Q1215809": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q2378534": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q632603": "century value 1900 is after Rossetti's death; exact cataloguing date not imported",
    "Q2529591": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q2510869": "1560 is after Bosch's death and may describe a copy; exact cataloguing date not imported",
    "Q3492887": "1597 is after Leonardo's death and the item/image attribution is inconsistent; exact cataloguing date not imported",
    "Q1215717": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q1995698": "1530 is after Bosch's death; exact cataloguing date not imported",
    "Q19857229": "1442 is after Jan van Eyck's death; exact cataloguing date not imported",
    "Q3877893": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q48389324": "century value 1800 is a round date for Kōrin; exact cataloguing date not imported",
    "Q20177902": "1799 is after Chardin's death; exact cataloguing date not imported",
    "Q61623484": "1850 is before Munch's birth; exact cataloguing date not imported",
    "Q3605518": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q18154688": "century value 1800 is before Whistler's birth; exact cataloguing date not imported",
    "Q3697611": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q3842699": "century value 1500 is after Fra Angelico's death; exact cataloguing date not imported",
    "Q104880224": "century value 1800 is after Watteau's death; exact cataloguing date not imported",
    "Q29359143": "century value 1700 is after Jan Steen's death; exact cataloguing date not imported",
    "Q17435948": "century value 1800 is after Canaletto's death; exact cataloguing date not imported",
    "Q4142048": "1827 is implausibly early for Mucha's Byzantine Heads; exact cataloguing date not imported",
    "Q47538327": "century value 1850 is after Géricault's death; exact cataloguing date not imported",
    "Q44462164": "1750 is before Ogata Kōrin's birth; exact cataloguing date not imported",
}

# Chinese Wikipedia/Wikidata parenthetical disambiguators are not part of titles when they merely repeat the painter
# or say the generic kind of object. Real subtitles in parentheses are kept.
GENERIC_ZH_DISAMBIGUATORS = {"绘画", "油画", "画作", "作品", "版画", "水彩画", "素描"}

def clean_zh_title(title, artist=None, artist_zh=None):
    if not title: return title
    m = re.match(r"^(.*?)[\s　]*[（(]([^（）()]+)[）)]$", title)
    if not m: return title
    inner = m.group(2).strip()
    principals = {x for x in (artist, artist_zh) if x}
    if inner in GENERIC_ZH_DISAMBIGUATORS or inner in principals or any(inner == x + "作品" for x in principals):
        return m.group(1).strip()
    return title

def image_extension_ok(url):
    return urllib.parse.urlparse(url).path.lower().endswith(IMAGE_EXTENSIONS)

def inception_year(value):
    # Values look like +1888-00-00T00:00:00Z. BCE dates are not useful for these painters' works.
    if not value or value.startswith("-"): return None
    m = re.match(r"^\+?(\d{4})", value)
    return int(m.group(1)) if m else None


def sizes(images):
    """Pixel count per image URL, from the Commons API, 50 files a request (one request a second)."""
    names = {urllib.parse.unquote(im.rsplit("/", 1)[-1]).replace("_", " "): im for im in images}
    out, keys = {}, list(names)
    for i in range(0, len(keys), 50):
        q = urllib.parse.urlencode({"action": "query", "format": "json", "prop": "imageinfo", "iiprop": "size",
                                    "titles": "|".join("File:" + k for k in keys[i:i + 50])}).encode()
        # POST: fifty long file names overflow a GET URL.
        req = urllib.request.Request("https://commons.wikimedia.org/w/api.php", data=q, headers={"User-Agent": UA})
        for t in range(6):
            try:
                with urllib.request.urlopen(req, timeout=60) as r: data = json.load(r)
                break
            except urllib.error.HTTPError as e:
                if e.code != 429 or t == 5: raise
                wait = int(e.headers.get("Retry-After", "0") or 0) or 30 * (t + 1)
                print(f"   commons 429, waiting {wait}s", file=sys.stderr); time.sleep(wait)
            except (urllib.error.URLError, OSError) as e:   # dropped TLS connection: try again
                if t == 5: raise
                print(f"   commons: {e}, retrying", file=sys.stderr); time.sleep(10 * (t + 1))
        norm = {n["to"]: n["from"] for n in data["query"].get("normalized", [])}
        for page in data["query"]["pages"].values():
            ii = (page.get("imageinfo") or [{}])[0]
            title = norm.get(page["title"], page["title"])[5:]
            if title in names: out[names[title]] = ii.get("width", 0) * ii.get("height", 0)
        time.sleep(2)
    print(f"   sizes: {len(out)} of {len(names)} images answered, {sum(1 for v in out.values() if v == 0)} without size")
    return out


def sparql(q):
    return get(ENDPOINT + urllib.parse.urlencode({"query": PREFIXES + q}))["results"]["bindings"]


def lifespans(ids):
    """Birth/death years for catalogue painters, used both to choose among multiple inception values and to audit output."""
    rows = sparql("""SELECT ?p ?birth ?death WHERE {
      VALUES ?p { %s }
      OPTIONAL { ?p wdt:P569 ?birth. }
      OPTIONAL { ?p wdt:P570 ?death. }
    }""" % " ".join("wd:" + q for q in ids))
    out = {}
    for r in rows:
        q = r["p"]["value"].rsplit("/", 1)[-1]
        cur = out.setdefault(q, {})
        for key, var in (("birth", "birth"), ("death", "death")):
            if var in r:
                y = inception_year(r[var]["value"])
                if y: cur[key] = min(cur.get(key, y), y) if key == "birth" else max(cur.get(key, y), y)
    return out


def qids(names):
    """All painters in one query by English label; where a label is shared, the person with most Wikipedia links wins."""
    values = " ".join(json.dumps(n) + "@en" for n in names)
    rows = sparql("""SELECT ?name ?p ?sl WHERE {
      VALUES ?name { %s }
      ?p rdfs:label ?name; wdt:P31 wd:Q5; wikibase:sitelinks ?sl.
    }""" % values)
    best = {}
    for r in rows:
        n, p, sl = r["name"]["value"], r["p"]["value"].rsplit("/", 1)[-1], int(r["sl"]["value"])
        if n not in best or sl > best[n][1]: best[n] = (p, sl)
    return {n: best[n][0] for n in best}


def label(var, lang="en"):
    return 'OPTIONAL { ?%s rdfs:label ?%sL FILTER(LANG(?%sL) = "%s") }' % (var, var, var, lang)


# Paintings in the broad sense: Wikidata files frescoes, murals, series and altarpieces apart from "painting", and
# without them The Last Supper and The Creation of Adam were missing. Prints and drawings stay; sculpture does not.
KINDS = ["Q3305213",   # painting
         "Q11060274",  # print
         "Q18218093",  # (print) — kept from the first catalogue
         "Q93184",     # drawing
         "Q28913685",  # woodblock print (The Great Wave)
         "Q22669139", "Q134194", "Q99516640", "Q16905550",   # fresco, fresco painting, wall painting, cycle of frescoes
         "Q15727816", "Q18573970",                           # painting series, group of paintings (Virgin of the Rocks)
         "Q79218", "Q475476", "Q144496",                     # triptych, diptych, altarpiece
         "Q18761202", "Q18887969"]                           # watercolour painting, copper engraving


def smaller_copy(category):
    """The largest image Commons can still scale in a work's own category: for works whose Wikidata image is a
    gigapixel Google Art Project scan (Lady with an Ermine, 1.28 GP)."""
    q = urllib.parse.urlencode({"action": "query", "format": "json", "generator": "categorymembers", "gcmtype": "file",
                                "gcmtitle": "Category:" + category, "gcmlimit": 100, "prop": "imageinfo", "iiprop": "size|url"})
    req = urllib.request.Request("https://commons.wikimedia.org/w/api.php?" + q, headers={"User-Agent": UA})
    for t in range(6):
        try:
            with urllib.request.urlopen(req, timeout=60) as r: data = json.load(r)
            break
        except urllib.error.HTTPError as e:
            if e.code != 429 or t == 5: return None
            time.sleep(int(e.headers.get("Retry-After", "0") or 0) or 30 * (t + 1))
    time.sleep(2)
    best = None
    for page in data.get("query", {}).get("pages", {}).values():
        ii = (page.get("imageinfo") or [{}])[0]
        px = ii.get("width", 0) * ii.get("height", 0)
        if 2_000_000 <= px <= MAX_PIXELS and page["title"].lower().endswith(IMAGE_EXTENSIONS) \
                and (best is None or px > best[0]):
            best = (px, "http://commons.wikimedia.org/wiki/Special:FilePath/" + urllib.parse.quote(page["title"][5:]))
    return best and best[1]


QUERY = """
SELECT ?item ?creator ?en ?zhs ?zh ?creatorL ?creatorZh ?inception ?image ?cat ?movementL ?genreL ?collectionL ?sl WHERE {
  VALUES ?creator { %s }
  VALUES ?kind { %s }
  ?item wdt:P170 ?creator; wdt:P31 ?kind; wdt:P18 ?image; wikibase:sitelinks ?sl.
  FILTER(?sl >= 2)
  OPTIONAL { ?item rdfs:label ?en FILTER(LANG(?en) = "en") }
  OPTIONAL { ?item rdfs:label ?zhs FILTER(LANG(?zhs) = "zh-hans") }
  OPTIONAL { ?item rdfs:label ?zh FILTER(LANG(?zh) = "zh") }
  OPTIONAL { ?creator rdfs:label ?creatorL FILTER(LANG(?creatorL) = "en") }
  OPTIONAL { ?creator rdfs:label ?creatorZh FILTER(LANG(?creatorZh) = "zh-hans") }
  OPTIONAL { ?item wdt:P571 ?inception. }
  OPTIONAL { ?item wdt:P373 ?cat. }
  OPTIONAL { ?item wdt:P135 ?movement. %s }
  OPTIONAL { ?item wdt:P136 ?genre. %s }
  OPTIONAL { ?item wdt:P195 ?collection. %s }
}""" % ("%s", " ".join("wd:" + k for k in KINDS), label("movement"), label("genre"), label("collection"))


def main(only=None):
    names = [n.strip() for n in (only or PAINTERS).replace("\n", " ").split(";") if n.strip()]
    found = qids(names)
    # Painters whose English label is missing from QLever's index or ambiguous there; checked by work count
    # (each has hundreds of works with images, wdt:P170) on 2026-12-06.
    found.update({k: q for k, q in {"Albrecht Dürer": "Q5580", "Tintoretto": "Q9319", "Canaletto": "Q182664",
                  "Élisabeth Vigée Le Brun": "Q213163", "Camille Corot": "Q148475",
                  "John Singer Sargent": "Q155626", "Paul Klee": "Q44007", "Ito Jakuchu": "Q1240575"}.items() if k in names})
    for n in names: print(f"{n:40s} {found.get(n)}")
    ids = {q: n for n, q in found.items()}
    painter_lifespans = lifespans(list(ids))
    works = {}
    keys = list(ids)
    for i in range(0, len(keys), 4):
        batch = keys[i:i + 4]
        rows = sparql(QUERY % " ".join("wd:" + k for k in batch))
        per = {}
        for b in rows:
            v = lambda k: b.get(k, {}).get("value")
            item = v("item").rsplit("/", 1)[-1]
            w = per.setdefault(item, {"id": item, "title": TITLE_OVERRIDE.get(item) or v("en") or v("zhs") or v("zh"), "titleZh": v("zhs") or v("zh"),
                                      # The painter's name as listed above: QLever lacks some English labels, and Wikidata's
                                      # long forms ("Jacopo Tintoretto") would split one painter into two in the filter.
                                      "artist": ids[v("creator").rsplit("/", 1)[-1]],
                                      "artistZh": PAINTER_ZH.get(ids[v("creator").rsplit("/", 1)[-1]]),
                                      "year": None, "inceptions": [], "images": [], "sl": int(v("sl")),
                                      "movement": None, "genre": None, "collection": None})
            if v("image") not in w["images"]: w["images"].append(v("image"))
            if v("cat"): w["cat"] = v("cat")
            if v("inception") and v("inception") not in w["inceptions"]: w["inceptions"].append(v("inception"))
            for k, src in (("movement", "movementL"), ("genre", "genreL"), ("collection", "collectionL")):
                if not w[k] and v(src) and not v(src).startswith("http"): w[k] = v(src)
        by_artist = {}
        for w in per.values():
            if w["title"] and not w["title"].startswith("Q"): by_artist.setdefault(w["artist"], []).append(w)
        for lst in by_artist.values():
            # No per-image HEAD check here: checking ~3000 images tripped Commons' rate limit (HTTP 429,
            # Retry-After 600; evidence/catalog/build-commons-429.log). The rare original too large to scale
            # (HTTP 422) fails in the app like any other download.
            # A few spare candidates per painter replace works whose only image is too large to scale (see sizes()).
            ranked = sorted(lst, key=lambda w: -w["sl"])
            for w in ranked[:PER_ARTIST + 6] + [w for w in ranked[PER_ARTIST + 6:] if w["sl"] >= MUST_SL]:
                works[w["id"]] = w
        print(f"   batch {i // 4 + 1}: {len(per)} found, total {len(works)}")
        time.sleep(1)
    # Choose an inception consistent with the painter's life. This matters when Wikidata has several values:
    # Giotto's Adoration, Rubens's Assumption and Goya's Burial of the Sardine each carry one correct year-value and
    # one century-precision round year. Singleton bad values use YEAR_OVERRIDE; still-invalid years are omitted below.
    for w in works.values():
        if w["id"] in IMAGE_OVERRIDE: w["images"] = [IMAGE_OVERRIDE[w["id"]]] + w["images"]
        years = [y for y in (inception_year(v) for v in w.pop("inceptions", [])) if y]
        span = painter_lifespans.get({v: k for k, v in ids.items()}.get(w["artist"], ""), {})
        birth, death = span.get("birth"), span.get("death")
        valid = [y for y in years if (birth is None or y >= birth) and (death is None or y <= death)]
        w["year"] = YEAR_OVERRIDE.get(w["id"], valid[0] if valid else (years[0] if years else None))
        w["titleZh"] = clean_zh_title(w.get("titleZh"), w.get("artist"), w.get("artistZh"))
    info = sizes({im for w in works.values() for im in w["images"]})
    dropped, kept, per = [], {}, {}
    for w in sorted(works.values(), key=lambda w: -w["sl"]):
        ok = [im for im in w.pop("images") if image_extension_ok(im) and 0 < info.get(im, 0) <= MAX_PIXELS]
        cat = w.pop("cat", None)
        if per.get(w["artist"], 0) >= PER_ARTIST and w["sl"] < MUST_SL: continue
        if not ok and cat and w["sl"] >= 8: ok = [im for im in [smaller_copy(cat)] if im]
        if not ok: dropped.append(f'{w["artist"]}: {w["title"]}'); continue
        w["image"] = ok[0]; kept[w["id"]] = w; per[w["artist"]] = per.get(w["artist"], 0) + 1
    print(f"   {len(dropped)} works dropped, no scalable image: {dropped[:12]}")
    works = kept
    out = list(works.values())
    painters_out = {name: painter_lifespans.get(qid, {}) for name, qid in found.items()}
    if only:   # keep every other painter's works from the current catalogue
        old = json.loads(OUT.read_text())
        out += [w for w in old["works"] if w["artist"] not in names]
        painters_out = {**old.get("painters", {}), **painters_out}
    omitted_years, undocumented = [], []
    for w in out:
        span = painters_out.get(w["artist"], {})
        y = w.get("year")
        if y is not None and ((span.get("birth") is not None and y < span["birth"]) or (span.get("death") is not None and y > span["death"])):
            if w["id"] not in YEAR_OMIT: undocumented.append(f'{w["id"]} {w["artist"]}: {w["title"]} ({y})')
            else: omitted_years.append(f'{w["artist"]}: {w["title"]} ({y}) — {YEAR_OMIT[w["id"]]}')
            w["year"] = None
    if undocumented:
        raise RuntimeError("undocumented lifespan-inconsistent years; correct or add a documented omission: " + "; ".join(undocumented[:12]))
    if omitted_years: print(f"   omitted {len(omitted_years)} documented lifespan-inconsistent years: {omitted_years[:12]}")
    out.sort(key=lambda w: -w["sl"])
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps({"built": time.strftime("%Y-%m-%d"), "painters": painters_out, "works": out}, ensure_ascii=False, indent=0))
    print(f"wrote {len(out)} works → {OUT}")


if __name__ == "__main__":
    main(sys.argv[2] if len(sys.argv) > 2 and sys.argv[1] == "--only" else None)
