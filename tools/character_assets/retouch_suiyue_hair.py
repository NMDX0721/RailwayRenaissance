"""Reduce baked lighting bands while keeping the Meshy hair's fine strand texture."""

import sys
from pathlib import Path

import cv2
import numpy as np


def blur(image, sigma):
    return cv2.GaussianBlur(image, (0, 0), sigma)


def retouch(source, destination):
    image = cv2.imread(str(source), cv2.IMREAD_UNCHANGED)
    if image is None or image.ndim != 3 or image.shape[2] not in (3, 4) or image.dtype != np.uint8:
        raise ValueError(f"Expected an 8-bit RGB(A) hair atlas: {source}")

    color = image[:, :, :3].astype(np.float32)
    blue, green, red = cv2.split(color)
    value = cv2.cvtColor(color, cv2.COLOR_BGR2GRAY)
    # Select the muted violet hair while excluding red ribbon, skin and atlas gaps.
    hair = (value > 20) & (red - green < 36) & (red - blue < 29) & (blue > green - 4)
    if image.shape[2] == 4:
        hair &= image[:, :, 3] > 0
    mask = hair.astype(np.float32)
    coverage = blur(mask, 4.0)
    base = blur(value * mask, 4.0) / np.maximum(coverage, .001)
    grain = value - base

    # Long, fine marks have a stronger gradient across the fibre than along it.
    # Dampen texture impulses where there is no clear direction.
    fine = blur(grain, .75)
    du = cv2.Sobel(fine, cv2.CV_32F, 1, 0, ksize=3)
    dv = cv2.Sobel(fine, cv2.CV_32F, 0, 1, ksize=3)
    uu, vv, uv = (blur(component, 2.8) for component in (du * du, dv * dv, du * dv))
    alignment = np.sqrt((uu - vv) ** 2 + 4 * uv ** 2) / (uu + vv + 20)

    midpoint = float(np.median(value[hair]))
    # Compress large baked glints. Keep a soft low-frequency base and lift only the
    # underlying narrow, directional marks. Strong pixel edges retain a soft rolloff.
    base_delta = np.maximum(base - midpoint, 0) * -.44 + np.minimum(base - midpoint, 0) * -.16
    fine_delta = (.55 + .8 * alignment) * np.clip(fine, -7, 7) - .43 * (grain - fine)
    amount = np.clip((coverage - .35) / .45, 0, 1) * mask
    offset = ((base_delta + fine_delta) * amount)[:, :, None]
    result = image.copy()
    result[:, :, :3] = np.clip(np.rint(color + offset), 0, 255).astype(np.uint8)
    if not cv2.imwrite(str(destination), result):
        raise OSError(f"Could not write {destination}")
    print(f"Retouched {np.count_nonzero(np.any(result != image, axis=2)):,} hair atlas pixels")


if __name__ == "__main__":
    retouch(Path(sys.argv[1]), Path(sys.argv[2]))
