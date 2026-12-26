"""Run with uv run --no-project --with resvg-py ArtSource/bake_ui.py."""
from pathlib import Path
import resvg_py

source = Path(__file__).resolve().parent
for name, scale in [('MoneyWazoo', 3), ('PostBox', 2), ('CashSmoke', 2)]:
    data = resvg_py.svg_to_bytes(svg_path=str(source / (name + '.svg')), zoom=scale)
    (source.parent / 'Assets/Resources' / (name + '.png')).write_bytes(data)
