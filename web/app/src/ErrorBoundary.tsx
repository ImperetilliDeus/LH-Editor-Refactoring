import { Component, type ErrorInfo, type ReactNode } from 'react';
import { loadCore } from './core/lhCore';

interface ErrorBoundaryState {
  message: string | null;
}

interface ErrorBoundaryProps {
  children: ReactNode;
  // Shown in place of the children instead of the page-wide notice, for a part of the page the rest can do without.
  fallback?: (message: string) => ReactNode;
}

// A drawing error replaces the page with this notice instead of a blank page. The document still lives in the core,
// so it can be downloaded before reloading.
export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  state: ErrorBoundaryState = { message: null };

  static getDerivedStateFromError(error: unknown): ErrorBoundaryState {
    return { message: error instanceof Error ? error.message : String(error) };
  }

  componentDidCatch(error: unknown, info: ErrorInfo) {
    console.error(error, info.componentStack);
  }

  private rescue = async () => {
    try {
      const core = await loadCore();
      const result = core.editor.save();
      if (!result.ok) {
        window.alert(`작업 파일을 만들지 못했습니다: ${result.error}`);
        return;
      }

      const url = URL.createObjectURL(new Blob(['﻿' + result.text], { type: 'application/json' }));
      const link = document.createElement('a');
      link.href = url;
      link.download = '복구.lhscene';
      link.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 0);
    } catch (reason) {
      window.alert(`작업 파일을 만들지 못했습니다: ${String(reason)}`);
    }
  };

  render() {
    if (this.state.message === null) {
      return this.props.children;
    }

    if (this.props.fallback) {
      return this.props.fallback(this.state.message);
    }

    return (
      <div className="fatal-error" role="alert">
        <h1>화면을 그리다 오류가 났습니다</h1>
        <p>{this.state.message}</p>
        <p>편집 중이던 문서는 아직 남아 있을 수 있습니다. 먼저 내려받은 뒤 페이지를 다시 불러오세요.</p>
        <div className="fatal-error-actions">
          <button type="button" onClick={() => void this.rescue()}>
            작업 파일 내려받기
          </button>
          <button type="button" onClick={() => window.location.reload()}>
            다시 불러오기
          </button>
        </div>
      </div>
    );
  }
}
