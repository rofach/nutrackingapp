import { DecimalPipe } from '@angular/common';
import { Component, ElementRef, computed, DestroyRef, effect, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { finalize } from 'rxjs';
import { MetabolicStatus } from '../../analytics/analytics.models';
import { extractApiError } from '../../core/interceptors/error.interceptor';
import { DIETARY_RESTRICTION_LABELS, DietaryRestriction, NutritionGoal } from '../../core/models/profile.models';
import {
  AiChatHistoryItemDto,
  AiNutritionContextSummaryDto,
  ChatMessageViewModel,
} from '../ai-assistant.models';
import { AiAssistantService } from '../ai-assistant.service';

const MAX_MESSAGE_LENGTH = 1500;
const MAX_HISTORY_TO_SEND = 10;
const DEFAULT_CONTEXT_DAYS = 7;

const QUICK_PROMPTS: readonly string[] = [
  'Що краще приготувати на вечерю, щоб добрати денну норму білка?',
  'Проаналізуй мій раціон за останній тиждень і підкажи, що покращити.',
  'Які здорові перекуси підійдуть під мої цілі та обмеження?',
  'Як рівномірно розподілити калорії та воду протягом дня?',
];

const METABOLIC_STATUS_LABELS: Record<MetabolicStatus, string> = {
  WithinNorm: 'У межах норми',
  CriticalDeficit: 'Критичний дефіцит',
  CalorieSurplus: 'Профіцит калорій',
  MicronutrientDeficit: 'Дефіцит мікронутрієнтів',
};

const GOAL_LABELS: Record<NutritionGoal, string> = {
  WeightLoss: 'Схуднення',
  Maintenance: 'Підтримка ваги',
  WeightGain: 'Набір маси',
};

@Component({
  imports: [
    DecimalPipe,
    FormsModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
  ],
  selector: 'app-ai-assistant-page',
  templateUrl: './ai-assistant-page.html',
  styleUrl: './ai-assistant-page.scss',
})
export class AiAssistantPage {
  private readonly aiService = inject(AiAssistantService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly messagesContainer = viewChild<ElementRef<HTMLDivElement>>('messagesContainer');

  protected readonly maxMessageLength = MAX_MESSAGE_LENGTH;
  protected readonly quickPrompts = QUICK_PROMPTS;

  protected readonly contextSummary = signal<AiNutritionContextSummaryDto | null>(null);
  protected readonly isContextLoading = signal<boolean>(true);
  protected readonly contextError = signal<string | null>(null);

  protected readonly includeUserContext = signal<boolean>(true);
  protected readonly draftMessage = signal<string>('');
  protected readonly messages = signal<ChatMessageViewModel[]>([]);
  protected readonly isSending = signal<boolean>(false);
  protected readonly sendError = signal<string | null>(null);
  protected readonly lastFailedPrompt = signal<string | null>(null);

  protected readonly canSend = computed(
    () =>
      !this.isSending() &&
      this.draftMessage().trim().length > 0 &&
      this.draftMessage().trim().length <= MAX_MESSAGE_LENGTH,
  );

  protected readonly draftLength = computed(() => this.draftMessage().length);

  protected readonly providerLabel = computed(() => {
    const provider = this.contextSummary()?.provider;
    if (provider === 'AzureOpenAI') {
      return 'Azure OpenAI';
    }
    if (provider === 'Mock') {
      return 'Локальний демо-режим';
    }
    return 'ШІ-сервіс';
  });

  constructor() {
    this.loadContext();

    effect(() => {
      this.messages();
      this.isSending();
      this.sendError();
      this.scrollToBottom();
    });
  }

  private scrollToBottom(): void {
    requestAnimationFrame(() => {
      const container = this.messagesContainer()?.nativeElement;
      if (!container) {
        return;
      }
      container.scrollTo({
        top: container.scrollHeight,
        behavior: 'smooth',
      });
    });
  }

  protected loadContext(): void {
    this.isContextLoading.set(true);
    this.contextError.set(null);

    this.aiService
      .getContext(DEFAULT_CONTEXT_DAYS)
      .pipe(
        finalize(() => this.isContextLoading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (summary) => {
          this.contextSummary.set(summary);
        },
        error: (err: unknown) => {
          this.contextError.set(extractApiError(err).message);
        },
      });
  }

  protected toggleIncludeContext(): void {
    this.includeUserContext.update((v) => !v);
  }

  protected useQuickPrompt(prompt: string): void {
    if (this.isSending()) {
      return;
    }
    this.submitMessage(prompt);
  }

  protected onComposerKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      if (this.canSend()) {
        this.submitMessage(this.draftMessage());
      }
    }
  }

  protected onSendSubmit(): void {
    if (!this.canSend()) {
      return;
    }
    this.submitMessage(this.draftMessage());
  }

  protected retryLastMessage(): void {
    const failed = this.lastFailedPrompt();
    if (!failed || this.isSending()) {
      return;
    }
    this.sendError.set(null);
    this.dispatchToApi(failed, this.buildHistoryPayload());
  }

  protected clearChat(): void {
    if (this.isSending()) {
      return;
    }
    this.messages.set([]);
    this.sendError.set(null);
    this.lastFailedPrompt.set(null);
  }

  protected getStatusLabel(status: MetabolicStatus): string {
    return METABOLIC_STATUS_LABELS[status] ?? status;
  }

  protected getGoalLabel(goal: NutritionGoal | null): string {
    return goal ? (GOAL_LABELS[goal] ?? goal) : 'Не задано';
  }

  protected getRestrictionLabel(restriction: DietaryRestriction): string {
    return DIETARY_RESTRICTION_LABELS[restriction] ?? restriction;
  }

  private submitMessage(rawText: string): void {
    const text = rawText.trim();
    if (!text || text.length > MAX_MESSAGE_LENGTH || this.isSending()) {
      return;
    }

    const historyPayload = this.buildHistoryPayload();
    const userMessage: ChatMessageViewModel = {
      id: `${Date.now()}-user`,
      role: 'user',
      content: text,
      timestamp: this.formatCurrentTime(),
    };

    this.messages.update((list) => [...list, userMessage]);
    this.draftMessage.set('');
    this.sendError.set(null);
    this.lastFailedPrompt.set(null);

    this.dispatchToApi(text, historyPayload);
  }

  private dispatchToApi(text: string, historyPayload: AiChatHistoryItemDto[]): void {
    this.isSending.set(true);

    this.aiService
      .sendMessage({
        message: text,
        history: historyPayload,
        includeUserContext: this.includeUserContext(),
        contextDays: DEFAULT_CONTEXT_DAYS,
      })
      .pipe(
        finalize(() => this.isSending.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (response) => {
          this.contextSummary.set(response.context);
          const assistantMessage: ChatMessageViewModel = {
            id: `${Date.now()}-assistant`,
            role: 'assistant',
            content: response.reply,
            timestamp: this.formatCurrentTime(),
            provider: response.provider,
            weightLossAdviceBlocked: response.weightLossAdviceBlocked,
            promptInjectionDetected: response.promptInjectionDetected,
            warningMessage: response.warningMessage,
          };
          this.messages.update((list) => [...list, assistantMessage]);
        },
        error: (err: unknown) => {
          this.lastFailedPrompt.set(text);
          this.sendError.set(extractApiError(err).message);
        },
      });
  }

  private buildHistoryPayload(): AiChatHistoryItemDto[] {
    return this.messages()
      .slice(-MAX_HISTORY_TO_SEND)
      .map((m) => ({ role: m.role, content: m.content }));
  }

  private formatCurrentTime(): string {
    return new Date().toLocaleTimeString('uk-UA', {
      hour: '2-digit',
      minute: '2-digit',
    });
  }
}
