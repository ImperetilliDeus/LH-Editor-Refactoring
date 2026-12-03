import type { PDFDocumentProxy } from 'pdfjs-dist';

// A picture the overlay draws: its pixels and size, with pixel (0, 0) at the top left as the editor counts them.
export interface OverlayPicture {
  image: CanvasImageSource;
  width: number;
  height: number;
}

// Where the picture came from: a plain image, or one page of a PDF that can be drawn again at another page.
export type OverlaySource =
  | { kind: 'image'; name: string }
  | { kind: 'pdf'; name: string; document: PDFDocumentProxy; pageCount: number; page: number };

export function isPdf(file: File): boolean {
  return file.name.toLowerCase().endsWith('.pdf');
}

export async function loadImage(file: File): Promise<OverlayPicture> {
  const bitmap = await createImageBitmap(file);
  return { image: bitmap, width: bitmap.width, height: bitmap.height };
}

// pdf.js is loaded the first time a PDF is opened, so pages that never open one do not download it.
export async function openPdf(file: File): Promise<PDFDocumentProxy> {
  const pdf = await import('./pdfSource');
  return pdf.openPdf(file);
}

export async function renderPdfPage(document: PDFDocumentProxy, page: number, longestSide: number): Promise<OverlayPicture> {
  const pdf = await import('./pdfSource');
  return pdf.renderPdfPage(document, page, longestSide);
}
