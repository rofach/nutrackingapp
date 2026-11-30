import {
  AfterViewInit,
  Component,
  ElementRef,
  NgZone,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { GOOGLE_CLIENT_ID } from '../../core/api-config';

interface GoogleCredentialResponse {
  credential?: string;
}

interface GoogleIdApi {
  initialize(config: {
    client_id: string;
    callback: (response: GoogleCredentialResponse) => void;
  }): void;
  renderButton(
    parent: HTMLElement,
    options: {
      theme?: 'outline' | 'filled_blue' | 'filled_black';
      size?: 'large' | 'medium' | 'small';
      text?: 'signin_with' | 'signup_with' | 'continue_with' | 'signin';
      shape?: 'rectangular' | 'pill' | 'circle' | 'square';
      width?: number;
      locale?: string;
    },
  ): void;
}

declare global {
  interface Window {
    google?: {
      accounts?: {
        id?: GoogleIdApi;
      };
    };
  }
}

const GIS_SCRIPT_URL = 'https://accounts.google.com/gsi/client';
let gisScriptPromise: Promise<void> | null = null;

function loadGisScript(): Promise<void> {
  if (typeof window === 'undefined') {
    return Promise.reject(new Error('Browser environment is required.'));
  }

  if (window.google?.accounts?.id) {
    return Promise.resolve();
  }

  if (!gisScriptPromise) {
    gisScriptPromise = new Promise<void>((resolve, reject) => {
      const existing = document.querySelector<HTMLScriptElement>(
        `script[src="${GIS_SCRIPT_URL}"]`,
      );
      if (existing) {
        existing.addEventListener('load', () => resolve(), { once: true });
        existing.addEventListener('error', () => reject(new Error('Failed to load Google script.')), {
          once: true,
        });
        return;
      }

      const script = document.createElement('script');
      script.src = GIS_SCRIPT_URL;
      script.async = true;
      script.defer = true;
      script.onload = () => resolve();
      script.onerror = () => {
        gisScriptPromise = null;
        reject(new Error('Failed to load Google script.'));
      };
      document.head.appendChild(script);
    });
  }

  return gisScriptPromise;
}

@Component({
  selector: 'app-google-signin-button',
  template: `
    <div class="google-btn-wrap" [class.google-btn-wrap--disabled]="disabled()">
      <div #buttonContainer class="google-btn-container"></div>
      @if (loadFailed()) {
        <p class="google-btn-error" role="alert">
          Не вдалося завантажити кнопку входу через Google.
        </p>
      }
    </div>
  `,
  styles: `
    .google-btn-wrap {
      display: flex;
      flex-direction: column;
      align-items: center;
      width: 100%;
    }
    .google-btn-wrap--disabled {
      pointer-events: none;
      opacity: 0.6;
    }
    .google-btn-container {
      width: 100%;
      display: flex;
      justify-content: center;
      min-height: 44px;
    }
    .google-btn-error {
      margin: 6px 0 0;
      font-size: 12px;
      color: #dc2626;
      text-align: center;
    }
  `,
})
export class GoogleSignInButton implements AfterViewInit {
  private readonly clientId = inject(GOOGLE_CLIENT_ID);
  private readonly ngZone = inject(NgZone);
  private readonly buttonContainer = viewChild<ElementRef<HTMLDivElement>>('buttonContainer');

  readonly text = input<'signin_with' | 'signup_with' | 'continue_with'>('continue_with');
  readonly disabled = input<boolean>(false);
  readonly credential = output<string>();

  protected readonly loadFailed = signal(false);

  ngAfterViewInit(): void {
    if (!this.clientId.trim()) {
      return;
    }

    void loadGisScript()
      .then(() => this.renderGoogleButton())
      .catch(() => this.loadFailed.set(true));
  }

  private renderGoogleButton(): void {
    const googleId = window.google?.accounts?.id;
    const container = this.buttonContainer()?.nativeElement;
    if (!googleId || !container) {
      this.loadFailed.set(true);
      return;
    }

    googleId.initialize({
      client_id: this.clientId,
      callback: (response) => {
        if (response.credential) {
          this.ngZone.run(() => this.credential.emit(response.credential!));
        }
      },
    });

    container.innerHTML = '';
    const containerWidth = Math.min(Math.max(Math.floor(container.clientWidth || 384), 240), 400);

    googleId.renderButton(container, {
      theme: 'outline',
      size: 'large',
      text: this.text(),
      shape: 'rectangular',
      width: containerWidth,
      locale: 'uk',
    });
  }
}
