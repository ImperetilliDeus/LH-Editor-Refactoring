import type { OverlayPicture } from './overlaySource';

// The core runs without ahead-of-time compilation in the browser, so big pictures are scaled down before
// recognition; walls stay many pixels thick at this size.
export const RecognitionLongestSide = 2000;

export interface PictureLuminance {
  gray: Uint8Array;
  width: number;
  height: number;
}

// The picture's luminance, one byte a pixel from the top left, scaled down so its longest side is at most
// longestSide. Transparent pixels count as white paper.
export function pictureLuminance(picture: OverlayPicture, longestSide = RecognitionLongestSide): PictureLuminance {
  const shrink = Math.min(1, longestSide / Math.max(picture.width, picture.height));
  const width = Math.max(1, Math.round(picture.width * shrink));
  const height = Math.max(1, Math.round(picture.height * shrink));
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const context = canvas.getContext('2d', { willReadFrequently: true });
  if (!context) {
    throw new Error('캔버스를 만들 수 없습니다.');
  }

  context.fillStyle = '#fff';
  context.fillRect(0, 0, width, height);
  context.drawImage(picture.image, 0, 0, width, height);
  const rgba = context.getImageData(0, 0, width, height).data;
  const gray = new Uint8Array(width * height);
  for (let i = 0, p = 0; i < gray.length; i++, p += 4) {
    gray[i] = Math.round(0.299 * rgba[p] + 0.587 * rgba[p + 1] + 0.114 * rgba[p + 2]);
  }

  return { gray, width, height };
}
