// Publishes the .NET wasm build of the core and copies its runtime files to public/lhcore, where the page loads them.
import { execFileSync } from 'node:child_process';
import { cpSync, existsSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const appRoot = join(dirname(fileURLToPath(import.meta.url)), '..');
const interopProject = join(appRoot, '..', 'LH.Web.Interop', 'LH.Web.Interop.csproj');
const publishRoot = join(appRoot, '..', 'LH.Web.Interop', 'bin', 'Release', 'net10.0', 'publish');
const publishDir = join(publishRoot, 'wwwroot', '_framework');
const targetDir = join(appRoot, 'public', 'lhcore', '_framework');

// Fingerprinted file names change with every build, so old copies are cleared rather than left to pile up.
rmSync(publishRoot, { recursive: true, force: true });
execFileSync('dotnet', ['publish', interopProject, '-c', 'Release', '-nologo'], { stdio: 'inherit' });

if (!existsSync(publishDir)) {
  throw new Error(`Publish output not found: ${publishDir}`);
}

rmSync(targetDir, { recursive: true, force: true });
cpSync(publishDir, targetDir, { recursive: true });
console.log(`Copied the core runtime to ${targetDir}`);
