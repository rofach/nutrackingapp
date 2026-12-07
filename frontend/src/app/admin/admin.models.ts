import { UserRole } from '../core/models/auth.models';

export interface AdminUsersOverviewDto {
  total: number;
  newLast7Days: number;
  newLast30Days: number;
  activeLast7Days: number;
  adminsCount: number;
}

export interface AdminActivityOverviewDto {
  totalFoodDiaryEntries: number;
  foodDiaryEntriesLast7Days: number;
  totalWaterEntries: number;
  totalWeightEntries: number;
  totalLocalProducts: number;
  totalExternalCachedProducts: number;
}

export interface AdminAiUsageOverviewDto {
  totalRequests: number;
  requestsLast7Days: number;
  azureOpenAiRequests: number;
  mockRequests: number;
  blockedInjectionRequests: number;
  criticalDeficitBlockedRequests: number;
  failedRequests: number;
  totalPromptTokens: number;
  totalCompletionTokens: number;
  totalTokens: number;
  tokensLast7Days: number;
}

export interface AdminOverviewDto {
  generatedAtUtc: string;
  users: AdminUsersOverviewDto;
  activity: AdminActivityOverviewDto;
  aiUsage: AdminAiUsageOverviewDto;
}

export interface AdminUserSummaryDto {
  userId: string;
  email: string;
  displayName: string | null;
  role: UserRole;
  authProvider: string;
  createdAtUtc: string;
  lastActivityAtUtc: string | null;
  foodDiaryEntriesCount: number;
  waterEntriesCount: number;
  weightEntriesCount: number;
  aiRequestsCount: number;
  aiTotalTokens: number;
}

export interface PagedAdminUsersDto {
  items: AdminUserSummaryDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UpdateUserRoleDto {
  role: UserRole;
}
