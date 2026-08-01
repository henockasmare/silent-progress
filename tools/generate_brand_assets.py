from pathlib import Path

from PIL import Image, ImageDraw


REPO_ROOT = Path(__file__).resolve().parents[1]
BRAND_DIR = REPO_ROOT / "src" / "AmbientGoals" / "Assets" / "Brand"
STORE_ASSETS_DIR = REPO_ROOT / "src" / "AmbientGoals" / "Packaging" / "Store" / "Assets"
MASTER_SIZE = 4096
VIEWBOX_SIZE = 1024
SCALE = MASTER_SIZE / VIEWBOX_SIZE
RESAMPLE = Image.Resampling.LANCZOS


def scaled(value: int) -> int:
    return round(value * SCALE)


def rounded_box(
    draw: ImageDraw.ImageDraw,
    bounds: tuple[int, int, int, int],
    radius: int,
    fill: tuple[int, int, int, int],
) -> None:
    draw.rounded_rectangle(
        tuple(scaled(value) for value in bounds),
        radius=scaled(radius),
        fill=fill,
    )


def render_app_master() -> Image.Image:
    image = Image.new("RGBA", (MASTER_SIZE, MASTER_SIZE), (0, 0, 0, 0))
    mask = Image.new("L", image.size, 0)
    mask_draw = ImageDraw.Draw(mask)
    mask_draw.rounded_rectangle(
        (scaled(64), scaled(64), scaled(960), scaled(960)),
        radius=scaled(208),
        fill=255,
    )

    gradient = Image.new("RGBA", image.size, (0, 0, 0, 0))
    gradient_pixels = gradient.load()
    top = (27, 28, 31)
    bottom = (14, 15, 17)
    for y in range(scaled(64), scaled(961)):
        amount = (y - scaled(64)) / max(1, scaled(896))
        color = tuple(round(start + (end - start) * amount) for start, end in zip(top, bottom))
        for x in range(scaled(64), scaled(961)):
            gradient_pixels[x, y] = (*color, 255)

    image.paste(gradient, (0, 0), mask)
    draw = ImageDraw.Draw(image)
    white = (247, 247, 245, 255)
    blue = (141, 188, 245, 255)
    rounded_box(draw, (250, 324, 774, 388), 32, white)
    rounded_box(draw, (250, 490, 774, 554), 32, white)
    rounded_box(draw, (250, 656, 550, 720), 32, blue)
    rounded_box(draw, (594, 656, 774, 720), 32, white)
    return image


def render_tray_master() -> Image.Image:
    image = Image.new("RGBA", (MASTER_SIZE, MASTER_SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    tile = (20, 21, 24, 255)
    white = (247, 247, 245, 255)
    rounded_box(draw, (64, 64, 960, 960), 208, tile)
    rounded_box(draw, (244, 290, 780, 382), 46, white)
    rounded_box(draw, (244, 466, 780, 558), 46, white)
    rounded_box(draw, (244, 642, 555, 734), 46, white)
    rounded_box(draw, (603, 642, 780, 734), 46, white)
    return image


def resize(master: Image.Image, size: int) -> Image.Image:
    return master.resize((size, size), RESAMPLE)


def save_ico(master: Image.Image, path: Path, sizes: list[int]) -> None:
    source = resize(master, max(sizes))
    source.save(
        path,
        format="ICO",
        sizes=[(size, size) for size in sizes],
        bitmap_format="png",
    )


def main() -> None:
    BRAND_DIR.mkdir(parents=True, exist_ok=True)
    STORE_ASSETS_DIR.mkdir(parents=True, exist_ok=True)
    app_master = render_app_master()
    tray_master = render_tray_master()

    resize(app_master, 1024).save(BRAND_DIR / "AmbientGoals.AppIcon.png")
    resize(app_master, 256).save(BRAND_DIR / "AmbientGoals.AppIcon.256.png")
    resize(tray_master, 256).save(BRAND_DIR / "AmbientGoals.TrayIcon.png")

    for filename, size in {
        "StoreLogo.png": 50,
        "Square44x44Logo.png": 44,
        "Square150x150Logo.png": 150,
    }.items():
        resize(app_master, size).save(STORE_ASSETS_DIR / filename)

    save_ico(
        app_master,
        BRAND_DIR / "AmbientGoals.ico",
        [16, 20, 24, 32, 40, 48, 64, 128, 256],
    )
    save_ico(
        tray_master,
        BRAND_DIR / "AmbientGoals.Tray.ico",
        [16, 20, 24, 32, 40, 48, 64],
    )


if __name__ == "__main__":
    main()
