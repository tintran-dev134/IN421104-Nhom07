import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { CheckCircle2, KeyRound, ShieldAlert, XCircle } from 'lucide-react'
import { ApiError, apiRequest } from '../lib/api'
import { formatDateTime, type ApprovalExecutionResponse } from '../types/api'
import { Alert, StatusBadge } from '../components/ui'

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
  const [reason, setReason] = useState('')
  const [showRejectBox, setShowRejectBox] = useState(false)
  const [processing, setProcessing] = useState(false)
  const [result, setResult] = useState<ApprovalExecutionResponse | null>(null)
  const [error, setError] = useState<{ status?: number; title: string; message: string } | null>(
    null,
  )

  const handleApprove = async () => {
    setError(null)
    setResult(null)
    const cleanToken = extractToken(token)
    if (!cleanToken) {
      setError({ title: 'Thiếu token', message: 'Vui lòng nhập token từ liên kết duyệt một lần.' })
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
      setError({ title: 'Thiếu token', message: 'Vui lòng nhập token từ liên kết duyệt một lần.' })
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

  return (
    <div className="mx-auto max-w-[640px] space-y-6">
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

      <div className="space-y-5 rounded-[12px] border border-[#e5e7eb] bg-white p-6">
        <div>
          <label className="mb-1.5 flex items-center gap-1.5 text-[13px] font-semibold text-[#101828]">
            <KeyRound className="size-4 text-[#1e40af]" />
            <span>Token duyệt một lần</span>
          </label>
          <input
            value={token}
            onChange={(e) => setToken(e.target.value)}
            placeholder="Dán raw token từ liên kết duyệt..."
            className="h-11 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 font-mono text-[13px] text-[#101828] focus:border-[#1e40af] focus:ring-2 focus:ring-[#1e40af]/15 focus:outline-none"
          />
        </div>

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
            <span>{processing ? 'Đang xử lý...' : 'Duyệt phiếu (Approve)'}</span>
          </button>

          {!showRejectBox ? (
            <button
              type="button"
              disabled={processing}
              onClick={() => setShowRejectBox(true)}
              className="inline-flex h-10 flex-1 items-center justify-center gap-2 rounded-[8px] border border-[#fecdca] bg-white px-4 text-[13px] font-semibold text-[#b42318] transition hover:bg-[#fef3f2] disabled:opacity-60"
            >
              <XCircle className="size-4" />
              <span>Từ chối (Reject)</span>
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
