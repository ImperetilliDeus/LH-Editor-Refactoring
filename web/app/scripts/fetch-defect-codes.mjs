// Fetches the LH defect code list the editor loads at run time (LhDefectCodeService) and writes it to
// web/data/lh-defect-codes.json, which the web version reads. The server does not allow browser requests (CORS), so
// the list is kept as a committed snapshot: run `npm run fetch:defects` when the server list changes, then commit.
import { writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const endpoint = 'https://lhbaro.lh.or.kr/api/selectMblMntnFlwCsList.do';
const appRoot = join(dirname(fileURLToPath(import.meta.url)), '..');
const outputPath = join(appRoot, '..', 'data', 'lh-defect-codes.json');

// LhDefectCodeService.NormalizeDefectCodeJson: a bare list, an object that already holds mtrlList, or the server
// envelope whose body.resultData holds the list as JSON text (sometimes encoded twice).
function readList(text) {
  const trimmed = text.trim();
  if (trimmed.startsWith('[')) {
    return JSON.parse(trimmed);
  }

  const parsed = JSON.parse(trimmed);
  if (Array.isArray(parsed.mtrlList)) {
    return parsed.mtrlList;
  }

  let resultData = parsed?.body?.resultData;
  if (typeof resultData !== 'string' || resultData.trim() === '') {
    throw new Error('The response has no body.resultData.');
  }

  resultData = resultData.trim();
  if (resultData.startsWith('"')) {
    resultData = JSON.parse(resultData).trim();
  }

  return JSON.parse(resultData);
}

const response = await fetch(endpoint, {
  method: 'POST',
  headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
  body: '{}',
});
if (!response.ok) {
  console.error(`Request failed: ${response.status} ${response.statusText}`);
  process.exit(1);
}

const list = readList(await response.text());
if (!Array.isArray(list) || list.length === 0) {
  console.error('The server returned no defect codes; the snapshot is left as it was.');
  process.exit(1);
}

const fields = ['mblSpceCd', 'mblSpceCdNm', 'mblLocCd', 'mblLocCdNm', 'mblMtrlCd', 'mblMtrlCdNm'];
const mtrlList = list.map((item) => Object.fromEntries(fields.map((field) => [field, item?.[field] ?? ''])));
const snapshot = { source: endpoint, fetchedAt: new Date().toISOString().slice(0, 10), mtrlList };
writeFileSync(outputPath, `${JSON.stringify(snapshot, null, 2)}\n`, 'utf8');
console.log(`Wrote ${mtrlList.length} defect codes to ${outputPath}`);
