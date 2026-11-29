import { Service, signal } from '@angular/core';

export type NotificationType = 'error' | 'info' | 'success';

export interface AppNotification {
  id: number;
  type: NotificationType;
  message: string;
  code?: string;
}

@Service()
export class NotificationService {
  private nextId = 1;
  private readonly timers = new Map<number, ReturnType<typeof setTimeout>>();

  readonly notifications = signal<AppNotification[]>([]);

  showError(message: string, code?: string): void {
    this.push('error', message, code);
  }

  showInfo(message: string): void {
    this.push('info', message);
  }

  showSuccess(message: string): void {
    this.push('success', message);
  }

  dismiss(id: number): void {
    const timer = this.timers.get(id);
    if (timer) {
      clearTimeout(timer);
      this.timers.delete(id);
    }
    this.notifications.update((items) => items.filter((item) => item.id !== id));
  }

  clear(): void {
    for (const timer of this.timers.values()) {
      clearTimeout(timer);
    }
    this.timers.clear();
    this.notifications.set([]);
  }

  private push(type: NotificationType, message: string, code?: string): void {
    const trimmed = message.trim();
    if (!trimmed) {
      return;
    }

    const existing = this.notifications().find(
      (item) => item.type === type && item.message === trimmed && item.code === code,
    );
    if (existing) {
      return;
    }

    const id = this.nextId++;
    const notification: AppNotification = { id, type, message: trimmed, code };

    this.notifications.update((items) => [...items.slice(-2), notification]);

    const timer = setTimeout(() => {
      this.dismiss(id);
    }, 6000);
    this.timers.set(id, timer);
  }
}
