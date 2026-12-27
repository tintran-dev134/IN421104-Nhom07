export const UserRole = {
  Staff: 1,
  Manager: 2,
  Accountant: 3,
} as const
export type UserRoleValue = (typeof UserRole)[keyof typeof UserRole]

export const VoucherType = {
  Import: 1,
  Export: 2,
} as const
export type VoucherTypeValue = (typeof VoucherType)[keyof typeof VoucherType]

export const VoucherStatus = {
  Draft: 1,
  PendingApproval: 2,
  Approved: 3,
  Rejected: 4,
} as const
export type VoucherStatusValue = (typeof VoucherStatus)[keyof typeof VoucherStatus]

export const NotificationChannelType = {
  Email: 1,
  InApp: 2,
  Log: 3,
} as const
export type NotificationChannelValue =
  (typeof NotificationChannelType)[keyof typeof NotificationChannelType]

export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  traceId?: string
  errors?: Record<string, string[]>
}

export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  hasPreviousPage: boolean
  hasNextPage: boolean
}

export interface PaginationParams {
  pageNumber?: number
  pageSize?: number
  keyword?: string
  sortBy?: string
  sortDescending?: boolean
}

export interface AuthUser {
  id: string
  username: string
  email: string
  fullName: string
  role: UserRoleValue
}

export interface AuthResponse {
  accessToken: string
  refreshToken: string
  expiresAtUtc: string
  user: AuthUser
}

export interface Warehouse {
  id: string
  code: string
  name: string
  address: string
  isActive: boolean
  createdAt: string
  updatedAt?: string | null
}

export interface Product {
  id: string
  sku: string
  name: string
  unit: string
  unitPrice: number
  isActive: boolean
  createdAt: string
  updatedAt?: string | null
}

export interface UserItem {
  id: string
  username: string
  email: string
  fullName: string
  role: UserRoleValue
  isActive: boolean
  createdAt: string
  warehouseIds: string[]
}

export interface WarehouseStock {
  id: string
  warehouseId: string
  warehouseCode: string
  warehouseName: string
  productId: string
  productSku: string
  productName: string
  unit: string
  quantity: number
  updatedAt: string
}

export interface InventorySummaryReportItem {
  warehouseId: string
  warehouseCode: string
  warehouseName: string
  productCount: number
  totalQuantity: number
  totalStockValue: number
}

export interface VoucherHistoryReportItem {
  voucherId: string
  voucherCode: string
  warehouseCode: string
  warehouseName: string
  type: string
  status: string
  totalItems: number
  totalQuantity: number
  createdAt: string
  approvedAt?: string | null
}

export interface VoucherItemRequest {
  productId: string
  quantity: number
}

export interface VoucherItemResponse {
  id: string
  productId: string
  productSku: string
  productName: string
  unit: string
  quantity: number
}

export interface VoucherResponse {
  id: string
  voucherCode: string
  warehouseId: string
  warehouseCode: string
  warehouseName: string
  type: VoucherTypeValue
  status: VoucherStatusValue
  note?: string | null
  rejectionReason?: string | null
  createdBy: string
  creatorUsername: string
  createdAt: string
  updatedAt?: string | null
  approvedBy?: string | null
  approvedAt?: string | null
  items: VoucherItemResponse[]
}

export interface SubmitApprovalResponse {
  voucherId: string
  voucherCode: string
  status: VoucherStatusValue
  accountantEmail: string
  channel: NotificationChannelValue
  expiresAt: string
  approvalLink: string
}

export interface ApprovalExecutionResponse {
  voucherId: string
  voucherCode: string
  status: VoucherStatusValue
  processedBy: string
  processedAt: string
  rejectionReason?: string | null
}

export interface ApprovalPreviewItem {
  productId: string
  productSku: string
  productName: string
  unit: string
  quantity: number
  availableStock: number
}

export interface ApprovalPreviewResponse {
  voucherId: string
  voucherCode: string
  warehouseId: string
  warehouseCode: string
  warehouseName: string
  type: VoucherTypeValue
  status: VoucherStatusValue
  note?: string | null
  rejectionReason?: string | null
  creatorFullName: string
  creatorUsername: string
  createdAt: string
  expiresAt: string
  isUsed: boolean
  isExpired: boolean
  items: ApprovalPreviewItem[]
}

export function getRoleLabel(role: UserRoleValue | string): string {
  if (role === UserRole.Manager || role === 'Manager') return 'Manager'
  if (role === UserRole.Accountant || role === 'Accountant') return 'Accountant'
  return 'Staff'
}

export function getRoleDisplayVi(role: UserRoleValue | string): string {
  if (role === UserRole.Manager || role === 'Manager') return 'Quản lý'
  if (role === UserRole.Accountant || role === 'Accountant') return 'Kế toán'
  return 'Thủ kho'
}

export function normalizeVoucherType(type: VoucherTypeValue | string): 'Import' | 'Export' {
  if (type === VoucherType.Export || type === 'Export') return 'Export'
  return 'Import'
}

export function normalizeVoucherStatus(
  status: VoucherStatusValue | string,
): 'Draft' | 'PendingApproval' | 'Approved' | 'Rejected' {
  if (status === VoucherStatus.PendingApproval || status === 'PendingApproval') {
    return 'PendingApproval'
  }
  if (status === VoucherStatus.Approved || status === 'Approved') return 'Approved'
  if (status === VoucherStatus.Rejected || status === 'Rejected') return 'Rejected'
  return 'Draft'
}

export function formatCurrencyVnd(value: number): string {
  return new Intl.NumberFormat('vi-VN').format(value) + ' ₫'
}

export function formatNumber(value: number): string {
  return new Intl.NumberFormat('vi-VN').format(value)
}

export function formatDateTime(iso?: string | null): string {
  if (!iso) return '—'
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return '—'
  return new Intl.DateTimeFormat('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  }).format(date)
}
