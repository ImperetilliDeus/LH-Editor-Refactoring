import { GlobalWorkerOptions, getDocument, type PDFDocumentProxy } from 'pdfjs-dist';
import workerUrl from 'pdfjs-dist/build/pdf.worker.min.mjs?url';
import type { OverlayPicture } from './overlaySource';

GlobalWorkerOptions.workerSrc = workerUrl;

export async function openPdf(file: File): Promise<PDFDocumentProxy> {
  return getDocument({ data: new Uint8Array(await file.arrayBuffer()) }).promise;
}

// Draws a page (1-based) with its longer side at longestSide pixels, as the editor's PdfThumbnailLoader does for the
// first page.
export async function renderPdfPage(document: PDFDocumentProxy, page: number, longestSide: number): Promise<OverlayPicture> {
  const pdfPage = await document.getPage(page);
  const unscaled = pdfPage.getViewport({ scale: 1 });
  const scale = longestSide / Math.max(unscaled.width, unscaled.height);
  const viewport = pdfPage.getViewport({ scale });
  const canvas = window.document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(viewport.width));
  canvas.height = Math.max(1, Math.round(viewport.height));
  const context = canvas.getContext('2d');
  if (!context) {
    throw new Error('캔버스를 만들 수 없습니다.');
  }

  context.fillStyle = '#ffffff';
  context.fillRect(0, 0, canvas.width, canvas.height);
  await pdfPage.render({ canvasContext: context, viewport }).promise;
  return { image: canvas, width: canvas.width, height: canvas.height };
}
