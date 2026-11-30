import type { PlanLoadResult } from '../plan/types';

// The [JSExport] methods of web/LH.Web.Interop/LhCoreExports.cs.
interface LhCoreExports {
  CoreVersion(): string;
  LoadPlan(lhsceneText: string): string;
}

interface DotnetRuntime {
  getConfig(): { mainAssemblyName: string };
  getAssemblyExports(assemblyName: string): Promise<{ LH: { Web: { Interop: { LhCoreExports: LhCoreExports } } } }>;
}

export interface LhCore {
  version: string;
  loadPlan(lhsceneText: string): PlanLoadResult;
}

let corePromise: Promise<LhCore> | null = null;

// Starts the .NET runtime once; later calls share it. The runtime lives in public/lhcore (npm run build:core).
export function loadCore(): Promise<LhCore> {
  corePromise ??= startCore();
  return corePromise;
}

async function startCore(): Promise<LhCore> {
  const url = new URL('lhcore/_framework/dotnet.js', document.baseURI).href;
  const module = (await import(/* @vite-ignore */ url)) as { dotnet: { create(): Promise<DotnetRuntime> } };
  const runtime = await module.dotnet.create();
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  const core = exports.LH.Web.Interop.LhCoreExports;
  return {
    version: core.CoreVersion(),
    loadPlan: (lhsceneText) => JSON.parse(core.LoadPlan(lhsceneText)) as PlanLoadResult,
  };
}
