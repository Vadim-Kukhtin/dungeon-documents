"""Prepare a transparent printed crest at the size used by the scene's sprites."""
from pathlib import Path
from sys import argv
from PIL import Image, ImageOps

ui = Path(__file__).resolve().parents[1] / "Assets/Guild/Resources/Guild/UI"
art = Image.open(argv[1]).convert("RGBA")
art = art.crop(art.getchannel("A").getbbox())
art = ImageOps.contain(art, (260, 260), Image.Resampling.LANCZOS)
stamp = Image.new("RGBA", (290, 282))
stamp.alpha_composite(art, ((stamp.width-art.width)//2, (stamp.height-art.height)//2))
stamp.save(ui / "LeafSeal.png", optimize=True)
