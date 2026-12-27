import type { ReactNode } from 'react'
import { AlertCircle, CheckCircle2, ChevronLeft, ChevronRight, Search, X } from 'lucide-react'
import {
  getRoleLabel,
  normalizeVoucherStatus,
  normalizeVoucherType,
  type UserRoleValue,
  type VoucherStatusValue,
  type VoucherTypeValue,
} from '../types/api'

export function RoleBadge({ role }: { role: UserRoleValue | string }) {
  const label = getRoleLabel(role as UserRoleValue)
  const styles =
    label === 'Manager'
      ? 'bg-[#eef2ff] text-[#1e40af] border-[#c7d2fe]'
      : label === 'Accountant'
        ? 'bg-[#ecfdf3] text-[#027a48] border-[#abefc6]'
        : 'bg-[#f4f5f7] text-[#344054] border-[#e5e7eb]'

  return (
    <span
      className={`inline-flex h-6 items-center rounded-[6px] border px-2 text-[12px] font-semibold ${styles}`}
    >
      {label}
    </span>
  )
}

export function StatusBadge({ status }: { status: VoucherStatusValue | string }) {
  const normalized = normalizeVoucherStatus(status)
  const config = {
    Draft: {
      label: 'Nháp',
      className: 'bg-[#f4f5f7] text-[#475467] border-[#e5e7eb]',
      dot: 'bg-[#667085]',
    },
    PendingApproval: {
      label: 'Chờ duyệt',
      className: 'bg-[#fffaeb] text-[#b54708] border-[#fedf89]',
      dot: 'bg-[#f79009]',
    },
    Approved: {
      label: 'Đã duyệt',
      className: 'bg-[#ecfdf3] text-[#027a48] border-[#abefc6]',
      dot: 'bg-[#12b76a]',
    },
    Rejected: {
      label: 'Từ chối',
      className: 'bg-[#fef3f2] text-[#b42318] border-[#fecdca]',
      dot: 'bg-[#f04438]',
    },
  }[normalized]

  return (
    <span
      className={`inline-flex h-6 items-center gap-1.5 rounded-[6px] border px-2 text-[12px] font-medium whitespace-nowrap ${config.className}`}
    >
      <span className={`size-1.5 rounded-full ${config.dot}`} />
      {config.label}
    </span>
  )
}

export function TypeBadge({ type }: { type: VoucherTypeValue | string }) {
  const normalized = normalizeVoucherType(type)
  const isImport = normalized === 'Import'
  return (
    <span
      className={`inline-flex h-6 items-center rounded-[6px] border px-2 text-[12px] font-medium whitespace-nowrap ${
        isImport
          ? 'bg-[#eff8ff] text-[#175cd3] border-[#b2ddff]'
          : 'bg-[#f4f5f7] text-[#344054] border-[#d0d5dd]'
      }`}
    >
      {isImport ? 'Nhập kho' : 'Xuất kho'}
    </span>
  )
}

export function ActiveBadge({ isActive }: { isActive: boolean }) {
  return (
    <span
      className={`inline-flex h-6 items-center gap-1.5 rounded-[6px] border px-2 text-[12px] font-medium whitespace-nowrap ${
        isActive
          ? 'bg-[#ecfdf3] text-[#027a48] border-[#abefc6]'
          : 'bg-[#f4f5f7] text-[#667085] border-[#e5e7eb]'
      }`}
    >
      <span className={`size-1.5 rounded-full ${isActive ? 'bg-[#12b76a]' : 'bg-[#98a2b3]'}`} />
      {isActive ? 'Hoạt động' : 'Ngưng dùng'}
    </span>
  )
}

export function SearchInput({
  value,
  onChange,
  placeholder = 'Tìm kiếm...',
  className = '',
}: {
  value: string
  onChange: (value: string) => void
  placeholder?: string
  className?: string
}) {
  return (
    <div className={`relative ${className}`}>
      <Search className="pointer-events-none absolute top-1/2 left-3 size-[18px] -translate-y-1/2 text-[#667085]" />
      <input
        type="text"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        placeholder={placeholder}
        className="h-10 w-full rounded-[8px] border border-[#e5e7eb] bg-white pr-3 pl-9 text-[13px] text-[#101828] placeholder:text-[#667085] focus:border-[#1e40af] focus:ring-2 focus:ring-[#1e40af]/15 focus:outline-none"
      />
    </div>
  )
}

export function Pagination({
  pageNumber,
  pageSize,
  totalCount,
  totalPages,
  onPageChange,
  onPageSizeChange,
}: {
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
  onPageChange: (page: number) => void
  onPageSizeChange: (size: number) => void
}) {
  const start = totalCount === 0 ? 0 : (pageNumber - 1) * pageSize + 1
  const end = Math.min(pageNumber * pageSize, totalCount)
  const pages: number[] = []
  const maxPage = Math.max(1, totalPages)
  for (let p = Math.max(1, pageNumber - 2); p <= Math.min(maxPage, pageNumber + 2); p++) {
    pages.push(p)
  }

  return (
    <div className="flex flex-wrap items-center gap-3 border-t border-[#e5e7eb] bg-white px-4 py-3 text-[13px]">
      <p className="flex-1 text-[#475467] tabular-nums">
        Hiển thị <span className="font-semibold text-[#101828]">{start}–{end}</span> trong{' '}
        <span className="font-semibold text-[#101828]">{totalCount}</span> dòng
      </p>
      <div className="flex items-center gap-2">
        <span className="text-[12px] text-[#475467]">Số dòng / trang</span>
        <select
          value={pageSize}
          onChange={(e) => onPageSizeChange(Number(e.target.value))}
          className="h-8 rounded-[6px] border border-[#e5e7eb] bg-white px-2 text-[13px] font-semibold text-[#101828] focus:border-[#1e40af] focus:outline-none"
        >
          <option value={10}>10</option>
          <option value={20}>20</option>
          <option value={50}>50</option>
        </select>
      </div>
      <div className="flex items-center gap-1">
        <button
          type="button"
          disabled={pageNumber <= 1}
          onClick={() => onPageChange(pageNumber - 1)}
          className="inline-flex size-8 items-center justify-center rounded-[6px] border border-[#e5e7eb] bg-white text-[#344054] transition hover:bg-[#f9fafb] disabled:cursor-not-allowed disabled:opacity-40"
          aria-label="Trang trước"
        >
          <ChevronLeft className="size-4" />
        </button>
        {pages.map((p) => (
          <button
            key={p}
            type="button"
            onClick={() => onPageChange(p)}
            className={`inline-flex size-8 items-center justify-center rounded-[6px] text-[13px] font-semibold tabular-nums transition ${
              p === pageNumber
                ? 'bg-[#eef2ff] text-[#1e40af]'
                : 'border border-[#e5e7eb] bg-white text-[#101828] hover:bg-[#f9fafb]'
            }`}
          >
            {p}
          </button>
        ))}
        <button
          type="button"
          disabled={pageNumber >= maxPage}
          onClick={() => onPageChange(pageNumber + 1)}
          className="inline-flex size-8 items-center justify-center rounded-[6px] border border-[#e5e7eb] bg-white text-[#344054] transition hover:bg-[#f9fafb] disabled:cursor-not-allowed disabled:opacity-40"
          aria-label="Trang sau"
        >
          <ChevronRight className="size-4" />
        </button>
      </div>
    </div>
  )
}

export function Alert({
  variant = 'error',
  title,
  message,
  onClose,
}: {
  variant?: 'error' | 'success'
  title?: string
  message: string
  onClose?: () => void
}) {
  const isError = variant === 'error'
  return (
    <div
      className={`flex items-start gap-3 rounded-[8px] border px-4 py-3 text-[13px] ${
        isError
          ? 'border-[#fecdca] bg-[#fef3f2] text-[#b42318]'
          : 'border-[#abefc6] bg-[#ecfdf3] text-[#027a48]'
      }`}
    >
      {isError ? (
        <AlertCircle className="mt-0.5 size-4 shrink-0" />
      ) : (
        <CheckCircle2 className="mt-0.5 size-4 shrink-0" />
      )}
      <div className="min-w-0 flex-1">
        {title && <p className="font-semibold">{title}</p>}
        <p className={title ? 'mt-0.5' : ''}>{message}</p>
      </div>
      {onClose && (
        <button
          type="button"
          onClick={onClose}
          className="rounded p-0.5 opacity-70 hover:opacity-100"
          aria-label="Đóng thông báo"
        >
          <X className="size-4" />
        </button>
      )}
    </div>
  )
}

export function Modal({
  open,
  title,
  description,
  onClose,
  footer,
  maxWidth = 'max-w-[540px]',
  children,
}: {
  open: boolean
  title: string
  description?: string
  onClose: () => void
  footer?: ReactNode
  maxWidth?: string
  children: ReactNode
}) {
  if (!open) return null
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-[#101828]/40 p-4">
      <div
        className={`flex max-h-[90vh] w-full ${maxWidth} flex-col overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white shadow-xl`}
      >
        <div className="flex items-start justify-between gap-3 border-b border-[#e5e7eb] bg-[#f9fafb] px-5 py-4">
          <div className="min-w-0">
            <h2 className="text-[18px] font-bold text-[#101828]">{title}</h2>
            {description && <p className="mt-0.5 text-[12px] text-[#475467]">{description}</p>}
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-[6px] p-1 text-[#667085] hover:bg-[#e5e7eb]/60 hover:text-[#101828]"
            aria-label="Đóng"
          >
            <X className="size-4" />
          </button>
        </div>
        <div className="flex-1 overflow-y-auto px-5 py-4">{children}</div>
        {footer && (
          <div className="flex items-center justify-end gap-2 border-t border-[#e5e7eb] bg-[#f9fafb] px-5 py-3">
            {footer}
          </div>
        )}
      </div>
    </div>
  )
}

export function Drawer({
  open,
  title,
  description,
  onClose,
  footer,
  children,
}: {
  open: boolean
  title: string
  description?: string
  onClose: () => void
  footer?: ReactNode
  children: ReactNode
}) {
  if (!open) return null
  return (
    <div className="fixed inset-0 z-50 flex justify-end bg-[#101828]/40">
      <div className="flex h-full w-full max-w-[820px] min-w-0 flex-col overflow-hidden border-l border-[#e5e7eb] bg-white shadow-xl">
        <div className="flex items-start justify-between gap-3 border-b border-[#e5e7eb] bg-[#f9fafb] px-6 py-4">
          <div className="min-w-0">
            <h2 className="text-[18px] font-bold text-[#101828]">{title}</h2>
            {description && <p className="mt-0.5 text-[12px] text-[#475467]">{description}</p>}
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-[6px] p-1 text-[#667085] hover:bg-[#e5e7eb]/60 hover:text-[#101828]"
            aria-label="Đóng"
          >
            <X className="size-4" />
          </button>
        </div>
        <div className="min-w-0 flex-1 overflow-x-hidden overflow-y-auto px-6 py-5">{children}</div>
        {footer && (
          <div className="flex items-center justify-end gap-2 border-t border-[#e5e7eb] bg-[#f9fafb] px-6 py-3">
            {footer}
          </div>
        )}
      </div>
    </div>
  )
}
