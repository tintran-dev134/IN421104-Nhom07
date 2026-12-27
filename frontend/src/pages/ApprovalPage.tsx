import { useCallback, useEffect, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { CheckCircle2, FileSearch, KeyRound, ShieldAlert, XCircle } from 'lucide-react'
import { ApiError, apiRequest } from '../lib/api'
import {
  VoucherType,
  formatDateTime,
  formatNumber,
  type ApprovalExecutionResponse,
  type ApprovalPreviewResponse,
} from '../types/api'
import { Alert, StatusBadge, TypeBadge } from '../components/ui'

function extractToken(input: string): string {
  const trimmed = input.trim()
  if (!trimmed) return ''
  try {
    const url = new URL(trimmed)
    const fromQuery = url.searchParams.get('token')
    if (fromQuery) return fromQuery.trim()
  } catch {
    // Not a full URL; treat as raw token or query snippet
  }
  const match = trimmed.match(/[?&]token=([^&]+)/i)
  if (match?.[1]) return decodeURIComponent(match[1]).trim()
  return trimmed
}

export function ApprovalPage() {
  const [searchParams] = useSearchParams()
  const [token, setToken] = useState(() => searchParams.get('token') ?? '')
  const [preview, setPreview] = useState<ApprovalPreviewResponse | null>(null)
  const [loadingPreview, setLoadingPreview] = useState(false)
  const [reason, setReason] = useState('')
  const [showRejectBox, setShowRejectBox] = useState(false)
  const [processing, setProcessing] = useState(false)
  const [result, setResult] = useState<ApprovalExecutionResponse | null>(null)
  const [error, setError] = useState<{ status?: number; title: string; message: string } | null>(
    null,
  )

  const loadPreview = useCallback(async (rawInput: string) => {
    const cleanToken = extractToken(rawInput)
    if (!cleanToken) return
    setLoadingPreview(true)
    setError(null)
    try {
      const res = await apiRequest<ApprovalPreviewResponse>(
        `/api/approvals/preview?token=${encodeURIComponent(cleanToken)}`,
      )
      setPreview(res)
    } catch (err) {
      setPreview(null)
      if (err instanceof ApiError) {
        setError({
          status: err.status,
          title:
            err.status === 404
              ? 'Không tìm thấy liên kết duyệt'
              : err.status === 400
                ? 'Liên kết không hợp lệ'
                : 'Không thể tải thông tin phiếu',
          message: err.detail,
        })
      } else {
        setError({ title: 'Lỗi kết nối', message: 'Không thể tải thông tin phiếu cần duyệt.' })
      }
    } finally {
      setLoadingPreview(false)
    }
  }, [])

  useEffect(() => {
    const fromUrl = searchParams.get('token')
    if (fromUrl) {
      setToken(fromUrl)
      void loadPreview(fromUrl)
    }
  }, [searchParams, loadPreview])

  const handleApprove = async () => {
    setError(null)
    setResult(null)
    const cleanToken = extractToken(token)
    if (!cleanToken) {
      setError({ title: 'Thiếu mã duyệt', message: 'Vui lòng nhập liên kết hoặc mã duyệt phiếu.' })
      return
    }
    setProcessing(true)
    try {
      const res = await apiRequest<ApprovalExecutionResponse>('/api/approvals/approve', {
        method: 'POST',
        body: { token: cleanToken },
      })
      setResult(res)
      setShowRejectBox(false)
      setPreview((prev) =>
        prev ? { ...prev, status: res.status, isUsed: true } : prev,
      )
    } catch (err) {
      if (err instanceof ApiError) {
        const title =
          err.status === 409
            ? 'Không thể duyệt phiếu'
            : err.status === 400
              ? 'Liên kết đã hết hạn hoặc không hợp lệ'
              : err.status === 404
                ? 'Không tìm thấy liên kết duyệt'
                : 'Không thể xử lý yêu cầu'
        setError({ status: err.status, title, message: err.detail })
      } else {
        setError({ title: 'Lỗi kết nối', message: 'Không thể gửi yêu cầu duyệt phiếu.' })
      }
    } finally {
      setProcessing(false)
    }
  }

  const handleReject = async () => {
    setError(null)
    setResult(null)
    const cleanToken = extractToken(token)
    if (!cleanToken) {
      setError({ title: 'Thiếu mã duyệt', message: 'Vui lòng nhập liên kết hoặc mã duyệt phiếu.' })
      return
    }
    if (!reason.trim()) {
      setError({ title: 'Thiếu lý do từ chối', message: 'Vui lòng nhập lý do từ chối phiếu.' })
      return
    }
    setProcessing(true)
    try {
      const res = await apiRequest<ApprovalExecutionResponse>('/api/approvals/reject', {
        method: 'POST',
        body: { token: cleanToken, reason: reason.trim() },
      })
      setResult(res)
      setShowRejectBox(false)
      setPreview((prev) =>
        prev ? { ...prev, status: res.status, isUsed: true, rejectionReason: res.rejectionReason } : prev,
      )
    } catch (err) {
      if (err instanceof ApiError) {
        const title =
          err.status === 409
            ? 'Liên kết đã được sử dụng'
            : err.status === 400
              ? 'Liên kết đã hết hạn hoặc không hợp lệ'
              : 'Không thể xử lý yêu cầu'
        setError({ status: err.status, title, message: err.detail })
      } else {
        setError({ title: 'Lỗi kết nối', message: 'Không thể gửi yêu cầu từ chối phiếu.' })
      }
    } finally {
      setProcessing(false)
    }
  }

  const hasShortage =
    preview?.type === VoucherType.Export &&
    preview.items.some((item) => item.quantity > item.availableStock)

  return (
    <div className="mx-auto max-w-[760px] space-y-6">
      <div>
        <h1 className="text-[24px] font-bold tracking-tight text-[#101828]">
          Duyệt phiếu qua liên kết 1 lần
        </h1>
        <p className="mt-1 text-[14px] text-[#475467]">
          Kế toán xác nhận duyệt hoặc từ chối phiếu bằng liên kết bảo mật dùng một lần. Mỗi liên kết
          chỉ có hiệu lực cho một lần xử lý duy nhất.
        </p>
      </div>

      {error && (
        <Alert
          variant="error"
          title={error.title}
          message={error.message}
          onClose={() => setError(null)}
        />
      )}

      {result && (
        <div className="rounded-[12px] border border-[#abefc6] bg-[#ecfdf3] p-5 text-[13px] text-[#027a48]">
          <div className="flex items-start gap-3">
            <CheckCircle2 className="mt-0.5 size-5 shrink-0" />
            <div className="space-y-1.5">
              <p className="text-[15px] font-bold">
                Đã xử lý phiếu {result.voucherCode} thành công
              </p>
              <div className="flex items-center gap-2">
                <span>Trạng thái mới:</span>
                <StatusBadge status={result.status} />
              </div>
              <p>Thời điểm xử lý: {formatDateTime(result.processedAt)}</p>
              {result.rejectionReason && <p>Lý do từ chối: {result.rejectionReason}</p>}
            </div>
          </div>
        </div>
      )}

      {/* Token Input Card */}
      <div className="space-y-4 rounded-[12px] border border-[#e5e7eb] bg-white p-6">
        <div>
          <label className="mb-1.5 flex items-center gap-1.5 text-[13px] font-semibold text-[#101828]">
            <KeyRound className="size-4 text-[#1e40af]" />
            <span>Liên kết hoặc mã duyệt một lần</span>
          </label>
          <div className="flex flex-wrap items-center gap-2">
            <input
              value={token}
              onChange={(e) => setToken(e.target.value)}
              placeholder="Dán đường dẫn duyệt hoặc mã token..."
              className="h-11 min-w-[240px] flex-1 rounded-[8px] border border-[#e5e7eb] bg-white px-3 font-mono text-[13px] text-[#101828] focus:border-[#1e40af] focus:ring-2 focus:ring-[#1e40af]/15 focus:outline-none"
            />
            <button
              type="button"
              disabled={loadingPreview || !token.trim()}
              onClick={() => loadPreview(token)}
              className="inline-flex h-11 items-center gap-2 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-semibold text-[#1e40af] hover:bg-[#eef2ff] disabled:opacity-50"
            >
              <FileSearch className="size-4" />
              <span>{loadingPreview ? 'Đang tải...' : 'Xem chi tiết phiếu'}</span>
            </button>
          </div>
        </div>

        {/* Voucher Preview Details */}
        {preview && (
          <div className="space-y-4 rounded-[10px] border border-[#e5e7eb] bg-[#f9fafb] p-4 text-[13px]">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex flex-wrap items-center gap-2">
                <span className="font-mono text-[15px] font-bold text-[#1e40af]">
                  {preview.voucherCode}
                </span>
                <TypeBadge type={preview.type} />
                <StatusBadge status={preview.status} />
              </div>
              {preview.isUsed ? (
                <span className="rounded-[6px] border border-[#fecdca] bg-[#fef3f2] px-2 py-0.5 text-[12px] font-semibold text-[#b42318]">
                  Liên kết đã sử dụng
                </span>
              ) : preview.isExpired ? (
                <span className="rounded-[6px] border border-[#fedf89] bg-[#fffaeb] px-2 py-0.5 text-[12px] font-semibold text-[#b54708]">
                  Liên kết đã hết hạn
                </span>
              ) : (
                <span className="rounded-[6px] border border-[#abefc6] bg-[#ecfdf3] px-2 py-0.5 text-[12px] font-semibold text-[#027a48]">
                  Sẵn sàng xử lý
                </span>
              )}
            </div>

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              <div>
                <p className="text-[12px] text-[#667085]">Kho hàng</p>
                <p className="font-semibold text-[#101828]">
                  {preview.warehouseCode} — {preview.warehouseName}
                </p>
              </div>
              <div>
                <p className="text-[12px] text-[#667085]">Người lập phiếu</p>
                <p className="font-semibold text-[#101828]">
                  {preview.creatorFullName} ({preview.creatorUsername})
                </p>
              </div>
              <div>
                <p className="text-[12px] text-[#667085]">Ngày tạo</p>
                <p className="font-medium text-[#101828] tabular-nums">
                  {formatDateTime(preview.createdAt)}
                </p>
              </div>
              <div>
                <p className="text-[12px] text-[#667085]">Hạn liên kết</p>
                <p className="font-medium text-[#101828] tabular-nums">
                  {formatDateTime(preview.expiresAt)}
                </p>
              </div>
            </div>

            {preview.note && (
              <div>
                <p className="text-[12px] text-[#667085]">Ghi chú</p>
                <p className="mt-0.5 text-[#101828]">{preview.note}</p>
              </div>
            )}

            {hasShortage && !preview.isUsed && (
              <Alert
                variant="error"
                title="Cảnh báo tồn kho không đủ"
                message="Có mặt hàng có số lượng xuất lớn hơn tồn kho hiện tại. Phiếu sẽ không được duyệt để đảm bảo tồn kho không bị âm."
              />
            )}

            <div className="overflow-hidden rounded-[8px] border border-[#e5e7eb] bg-white">
              <table className="w-full text-left text-[13px]">
                <thead className="border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                  <tr>
                    <th className="px-3 py-2">SKU</th>
                    <th className="px-3 py-2">Sản phẩm</th>
                    <th className="px-3 py-2 text-right">Số lượng</th>
                    <th className="px-3 py-2 text-right">Tồn kho hiện tại</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#e5e7eb]">
                  {preview.items.map((item) => {
                    const isShort =
                      preview.type === VoucherType.Export && item.quantity > item.availableStock
                    return (
                      <tr key={item.productId} className={isShort ? 'bg-[#fef3f2]/60' : ''}>
                        <td className="px-3 py-2 font-mono text-[12px] font-semibold text-[#1e40af]">
                          {item.productSku}
                        </td>
                        <td className="px-3 py-2 font-medium text-[#101828]">
                          {item.productName}{' '}
                          <span className="text-[12px] text-[#667085]">({item.unit})</span>
                        </td>
                        <td
                          className={`px-3 py-2 text-right font-semibold tabular-nums ${
                            isShort ? 'text-[#b42318]' : 'text-[#101828]'
                          }`}
                        >
                          {formatNumber(item.quantity)}
                        </td>
                        <td className="px-3 py-2 text-right text-[#475467] tabular-nums">
                          {formatNumber(item.availableStock)}
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          </div>
        )}

        <div className="flex items-start gap-2.5 rounded-[8px] border border-[#e5e7eb] bg-[#f9fafb] p-3 text-[12px] text-[#475467]">
          <ShieldAlert className="mt-0.5 size-4 shrink-0 text-[#1e40af]" />
          <p>
            Khi duyệt phiếu <strong>Xuất kho</strong>, hệ thống tự động kiểm tra số lượng tồn: nếu
            số lượng xuất vượt quá hàng có sẵn trong kho, phiếu sẽ không được duyệt và liên kết vẫn
            giữ nguyên chưa sử dụng.
          </p>
        </div>

        {showRejectBox && (
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">
              Lý do từ chối <span className="text-[#b42318]">*</span>
            </label>
            <textarea
              rows={3}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="Nhập lý do từ chối để Thủ kho chỉnh sửa..."
              className="w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 py-2 text-[13px] focus:border-[#b42318] focus:outline-none"
            />
          </div>
        )}

        <div className="flex flex-wrap items-center gap-3 pt-1">
          <button
            type="button"
            disabled={processing}
            onClick={handleApprove}
            className="inline-flex h-10 flex-1 items-center justify-center gap-2 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white transition hover:bg-[#1d4ed8] disabled:opacity-60"
          >
            <CheckCircle2 className="size-4" />
            <span>{processing ? 'Đang xử lý...' : 'Duyệt phiếu'}</span>
          </button>

          {!showRejectBox ? (
            <button
              type="button"
              disabled={processing}
              onClick={() => setShowRejectBox(true)}
              className="inline-flex h-10 flex-1 items-center justify-center gap-2 rounded-[8px] border border-[#fecdca] bg-white px-4 text-[13px] font-semibold text-[#b42318] transition hover:bg-[#fef3f2] disabled:opacity-60"
            >
              <XCircle className="size-4" />
              <span>Từ chối phiếu</span>
            </button>
          ) : (
            <button
              type="button"
              disabled={processing}
              onClick={handleReject}
              className="inline-flex h-10 flex-1 items-center justify-center gap-2 rounded-[8px] bg-[#b42318] px-4 text-[13px] font-semibold text-white transition hover:bg-[#912018] disabled:opacity-60"
            >
              <XCircle className="size-4" />
              <span>Xác nhận từ chối</span>
            </button>
          )}
        </div>
      </div>
    </div>
  )
}
