"""Build workshop/preview.png from an in-game pause-menu screenshot.

    python make_preview.py <screenshot.jpg> <out.png>

Crops a square around the pause menu (Steam Deck 1280x800 capture), scales it to the Workshop thumbnail size,
and adds a title band.
"""
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

SIZE = 512
BAND = 92
# Square around the pause menu in a 1280x800 Steam Deck screenshot: "Paused" title at y~145, last button y~655 (9 buttons with Quick Give Up, Replay Seed).
CROP = (300, 105, 980, 785)
GOLD = (236, 196, 84)
CREAM = (238, 228, 205)
TITLE_FONT = "/System/Library/Fonts/Supplemental/Georgia Bold.ttf"
SUB_FONT = "/System/Library/Fonts/Supplemental/Georgia.ttf"


def main(src: str, out: str) -> None:
    shot = Image.open(src).convert("RGB")
    if shot.size != (1280, 800):
        raise SystemExit(f"expected a 1280x800 Steam Deck screenshot, got {shot.size}")

    menu = shot.crop(CROP).resize((SIZE, SIZE), Image.LANCZOS)
    canvas = menu.copy()

    # Soft dark gradient behind the title band so the text reads over the busy background.
    shade = Image.new("L", (SIZE, SIZE), 0)
    shade_draw = ImageDraw.Draw(shade)
    for y in range(SIZE - BAND - 40, SIZE):
        alpha = min(235, int(235 * (y - (SIZE - BAND - 40)) / 60))
        shade_draw.line([(0, y), (SIZE, y)], fill=alpha)
    canvas = Image.composite(Image.new("RGB", (SIZE, SIZE), (8, 12, 18)), canvas, shade)

    draw = ImageDraw.Draw(canvas)
    title_font = ImageFont.truetype(TITLE_FONT, 46)
    sub_font = ImageFont.truetype(SUB_FONT, 20)

    def centered(text: str, font: ImageFont.FreeTypeFont, y: int, fill) -> None:
        width = draw.textlength(text, font=font)
        x = (SIZE - width) / 2
        draw.text((x + 2, y + 2), text, font=font, fill=(0, 0, 0))
        draw.text((x, y), text, font=font, fill=fill)

    centered("Quick Reseed", title_font, SIZE - BAND + 4, GOLD)
    centered("New seed or the same one", sub_font, SIZE - BAND + 58, CREAM)

    canvas = canvas.filter(ImageFilter.UnsharpMask(radius=1.2, percent=60, threshold=2))
    canvas.save(out, "PNG", optimize=True)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
