import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Copy, Eye, Pencil, Plus, Send, Trash2 } from 'lucide-react'
import { useAuth } from '../context/AuthContext'
import { ApiError, apiRequest, buildQueryString } from '../lib/api'
import {
  NotificationChannelType,
  VoucherStatus,
  VoucherType,
  formatDateTime,
  formatNumber,
  type PagedResult,
  type Product,
  type SubmitApprovalResponse,
  type VoucherItemRequest,
  type VoucherResponse,
  type VoucherTypeValue,
  type Warehouse,
} from '../types/api'
import {
  Alert,
  Drawer,
  Modal,
  Pagination,
  SearchInput,
  StatusBadge,
  TypeBadge,
} from '../components/ui'

export function VouchersPage() {
  const { isStaff, isManager } = useAuth()
  const canMutate = isStaff || isManager

  const [warehouses, setWarehouses] = useState<Warehouse[]>([])
  const [warehousesLoaded, setWarehousesLoaded] = useState(false)
  const [products, setProducts] = useState<Product[]>([])
  const [data, setData] = useState<PagedResult<VoucherResponse> | null>(null)
  const [loading, setLoading] = useState(true)
  const [feedback, setFeedback] = useState<{ variant: 'error' | 'success'; message: string } | null>(
    null,
  )

  // Filters
  const [keyword, setKeyword] = useState('')
  const [warehouseId, setWarehouseId] = useState('')
  const [typeFilter, setTypeFilter] = useState('')
  const [statusFilter, setStatusFilter] = useState('')
  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(10)

  // Create/Edit Drawer
  const [drawerOpen, setDrawerOpen] = useState(false)
  const [editingVoucher, setEditingVoucher] = useState<VoucherResponse | null>(null)
  const [formWarehouseId, setFormWarehouseId] = useState('')
  const [formType, setFormType] = useState<VoucherTypeValue>(VoucherType.Import)
  const [formNote, setFormNote] = useState('')
  const [formItems, setFormItems] = useState<VoucherItemRequest[]>([{ productId: '', quantity: 1 }])
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  // Detail Drawer
  const [detailVoucher, setDetailVoucher] = useState<VoucherResponse | null>(null)

  // Delete Modal
  const [deleteTarget, setDeleteTarget] = useState<VoucherResponse | null>(null)
  const [deleting, setDeleting] = useState(false)

  // Submit Approval Modal
  const [submitTarget, setSubmitTarget] = useState<VoucherResponse | null>(null)
  const [accountantEmail, setAccountantEmail] = useState('thanhduy@stockhub.local')
  const [submittingApproval, setSubmittingApproval] = useState(false)
  const [approvalResult, setApprovalResult] = useState<SubmitApprovalResponse | null>(null)
  const [copied, setCopied] = useState(false)

  useEffect(() => {
    void Promise.all([
      apiRequest<PagedResult<Warehouse>>('/api/warehouses?pageNumber=1&pageSize=50'),
      apiRequest<PagedResult<Product>>('/api/products?pageNumber=1&pageSize=50'),
    ])
      .then(([wRes, pRes]) => {
        setWarehouses(wRes.items)
        setProducts(pRes.items)
      })
      .catch(() => {})
      .finally(() => setWarehousesLoaded(true))
  }, [])

  const loadVouchers = useCallback(async () => {
    setLoading(true)
    try {
      const qs = buildQueryString({
        keyword: keyword.trim() || undefined,
        warehouseId: warehouseId || undefined,
        type: typeFilter || undefined,
        status: statusFilter || undefined,
        sortBy: 'createdat',
        sortDescending: true,
        pageNumber,
        pageSize,
      })
      const res = await apiRequest<PagedResult<VoucherResponse>>(`/api/vouchers${qs}`)
      setData(res)
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể tải danh sách phiếu.',
      })
    } finally {
      setLoading(false)
    }
  }, [keyword, warehouseId, typeFilter, statusFilter, pageNumber, pageSize])

  useEffect(() => {
    const timer = setTimeout(() => {
      void loadVouchers()
    }, 200)
    return () => clearTimeout(timer)
  }, [loadVouchers])

  const openCreate = () => {
    setEditingVoucher(null)
    setFormWarehouseId(warehouses[0]?.id ?? '')
    setFormType(VoucherType.Import)
    setFormNote('')
    setFormItems([{ productId: products[0]?.id ?? '', quantity: 1 }])
    setFormError(null)
    setDrawerOpen(true)
  }

  const openEdit = (voucher: VoucherResponse) => {
    setEditingVoucher(voucher)
    setFormWarehouseId(voucher.warehouseId)
    setFormType(voucher.type)
    setFormNote(voucher.note ?? '')
    setFormItems(voucher.items.map((i) => ({ productId: i.productId, quantity: i.quantity })))
    setFormError(null)
    setDrawerOpen(true)
  }

  const handleSave = async (e: FormEvent) => {
    e.preventDefault()
    setFormError(null)

    const validItems = formItems.filter((i) => i.productId && i.quantity > 0)
    if (validItems.length === 0) {
      setFormError('Vui lòng thêm ít nhất 1 mặt hàng với số lượng > 0.')
      return
    }

    setSaving(true)
    try {
      if (editingVoucher) {
        await apiRequest<VoucherResponse>(`/api/vouchers/${editingVoucher.id}`, {
          method: 'PUT',
          body: { note: formNote.trim() || null, items: validItems },
        })
        setFeedback({ variant: 'success', message: `Đã cập nhật phiếu ${editingVoucher.voucherCode}.` })
      } else {
        if (!formWarehouseId) {
          setFormError('Vui lòng chọn kho.')
          setSaving(false)
          return
        }
        const created = await apiRequest<VoucherResponse>('/api/vouchers', {
          method: 'POST',
          body: {
            warehouseId: formWarehouseId,
            type: formType,
            note: formNote.trim() || null,
            items: validItems,
          },
        })
        setFeedback({ variant: 'success', message: `Đã tạo phiếu nháp ${created.voucherCode}.` })
      }
      setDrawerOpen(false)
      await loadVouchers()
    } catch (err) {
      setFormError(err instanceof ApiError ? err.detail : 'Không thể lưu phiếu.')
    } finally {
      setSaving(false)
    }
  }

  const handleDelete = async () => {
    if (!deleteTarget) return
    setDeleting(true)
    try {
      await apiRequest<void>(`/api/vouchers/${deleteTarget.id}`, { method: 'DELETE' })
      setFeedback({ variant: 'success', message: `Đã xóa phiếu nháp ${deleteTarget.voucherCode}.` })
      setDeleteTarget(null)
      await loadVouchers()
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể xóa phiếu.',
      })
      setDeleteTarget(null)
    } finally {
      setDeleting(false)
    }
  }

  const handleSubmitApproval = async (e: FormEvent) => {
    e.preventDefault()
    if (!submitTarget) return
    setSubmittingApproval(true)
    setFeedback(null)
    try {
      const approvalBaseUrl = `${window.location.origin}/approval`
      const res = await apiRequest<SubmitApprovalResponse>(
        `/api/approvals/vouchers/${submitTarget.id}/submit`,
        {
          method: 'POST',
          body: {
            accountantEmail: accountantEmail.trim(),
            channel: NotificationChannelType.Log,
            approvalBaseUrl,
          },
        },
      )
      setApprovalResult(res)
      setCopied(false)
      await loadVouchers()
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể gửi duyệt phiếu.',
      })
      setSubmitTarget(null)
    } finally {
      setSubmittingApproval(false)
    }
  }

  const handleCopyLink = async (link: string) => {
    try {
      await navigator.clipboard.writeText(link)
      setCopied(true)
    } catch {
      setCopied(false)
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-[24px] font-bold tracking-tight text-[#101828]">Phiếu nhập / xuất</h1>
          <p className="mt-1 text-[14px] text-[#475467]">
            Quản lý phiếu nháp, gửi duyệt một lần và theo dõi trạng thái xử lý.
          </p>
        </div>
        {canMutate && (
          <button
            type="button"
            disabled={isStaff && warehousesLoaded && warehouses.length === 0}
            onClick={openCreate}
            className="inline-flex h-10 items-center gap-2 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white transition hover:bg-[#1d4ed8] disabled:cursor-not-allowed disabled:opacity-50"
          >
            <Plus className="size-4" />
            <span>Tạo phiếu nháp</span>
          </button>
        )}
      </div>

      {isStaff && warehousesLoaded && warehouses.length === 0 && (
        <Alert
          variant="error"
          title="Chưa được phân công kho"
          message="Tài khoản của bạn chưa được gán kho nào nên không thể xem tồn kho hoặc tạo phiếu nhập/xuất. Vui lòng liên hệ Quản lý."
        />
      )}

      {feedback && (
        <Alert
          variant={feedback.variant}
          message={feedback.message}
          onClose={() => setFeedback(null)}
        />
      )}

      {/* Filters */}
      <div className="flex flex-wrap items-center gap-3">
        <SearchInput
          value={keyword}
          onChange={(v) => {
            setKeyword(v)
            setPageNumber(1)
          }}
          placeholder="Tìm theo mã phiếu hoặc ghi chú"
          className="w-full sm:w-[260px]"
        />
        <select
          value={warehouseId}
          onChange={(e) => {
            setWarehouseId(e.target.value)
            setPageNumber(1)
          }}
          className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] text-[#101828]"
        >
          <option value="">Tất cả kho</option>
          {warehouses.map((w) => (
            <option key={w.id} value={w.id}>
              {w.code} — {w.name}
            </option>
          ))}
        </select>
        <select
          value={typeFilter}
          onChange={(e) => {
            setTypeFilter(e.target.value)
            setPageNumber(1)
          }}
          className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] text-[#101828]"
        >
          <option value="">Tất cả loại</option>
          <option value={VoucherType.Import}>Nhập kho</option>
          <option value={VoucherType.Export}>Xuất kho</option>
        </select>
        <select
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value)
            setPageNumber(1)
          }}
          className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] text-[#101828]"
        >
          <option value="">Tất cả trạng thái</option>
          <option value={VoucherStatus.Draft}>Nháp</option>
          <option value={VoucherStatus.PendingApproval}>Chờ duyệt</option>
          <option value={VoucherStatus.Approved}>Đã duyệt</option>
          <option value={VoucherStatus.Rejected}>Từ chối</option>
        </select>
      </div>

      {/* Table */}
      <div className="overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[900px] border-collapse text-left text-[13px]">
            <thead>
              <tr className="h-10 border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                <th className="px-4">Mã phiếu</th>
                <th className="px-4">Kho</th>
                <th className="px-4">Loại</th>
                <th className="px-4">Trạng thái</th>
                <th className="px-4 text-right">Số dòng</th>
                <th className="px-4">Người tạo</th>
                <th className="px-4">Ngày tạo</th>
                <th className="px-4 text-right">Thao tác</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#e5e7eb]">
              {loading ? (
                <tr>
                  <td colSpan={8} className="px-4 py-10 text-center text-[#667085]">
                    Đang tải danh sách phiếu...
                  </td>
                </tr>
              ) : !data || data.items.length === 0 ? (
                <tr>
                  <td colSpan={8} className="px-4 py-10 text-center text-[#667085]">
                    Chưa có phiếu nhập/xuất nào.
                  </td>
                </tr>
              ) : (
                data.items.map((v) => {
                  const isDraft = v.status === VoucherStatus.Draft
                  return (
                    <tr key={v.id} className="h-12 hover:bg-[#f9fafb]">
                      <td className="px-4 font-mono text-[12px] font-semibold text-[#1e40af]">
                        {v.voucherCode}
                      </td>
                      <td className="px-4 text-[#475467]">
                        <span className="font-medium text-[#101828]">{v.warehouseCode}</span>
                        {' — '}
                        {v.warehouseName}
                      </td>
                      <td className="px-4">
                        <TypeBadge type={v.type} />
                      </td>
                      <td className="px-4">
                        <StatusBadge status={v.status} />
                      </td>
                      <td className="px-4 text-right font-medium tabular-nums">{v.items.length}</td>
                      <td className="px-4 text-[#475467]">{v.creatorUsername}</td>
                      <td className="px-4 text-[#667085] tabular-nums">
                        {formatDateTime(v.createdAt)}
                      </td>
                      <td className="px-4">
                        <div className="flex items-center justify-end gap-1">
                          <button
                            type="button"
                            onClick={() => setDetailVoucher(v)}
                            className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#f4f5f7] hover:text-[#101828]"
                            title="Xem chi tiết"
                          >
                            <Eye className="size-4" />
                          </button>
                          {canMutate && isDraft && (
                            <>
                              <button
                                type="button"
                                onClick={() => openEdit(v)}
                                className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#eef2ff] hover:text-[#1e40af]"
                                title="Sửa phiếu nháp"
                              >
                                <Pencil className="size-4" />
                              </button>
                              <button
                                type="button"
                                onClick={() => {
                                  setSubmitTarget(v)
                                  setApprovalResult(null)
                                }}
                                className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#1e40af] hover:bg-[#eef2ff]"
                                title="Gửi duyệt"
                              >
                                <Send className="size-4" />
                              </button>
                              <button
                                type="button"
                                onClick={() => setDeleteTarget(v)}
                                className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#b42318] hover:bg-[#fef3f2]"
                                title="Xóa phiếu nháp"
                              >
                                <Trash2 className="size-4" />
                              </button>
                            </>
                          )}
                        </div>
                      </td>
                    </tr>
                  )
                })
              )}
            </tbody>
          </table>
        </div>

        <Pagination
          pageNumber={data?.pageNumber ?? pageNumber}
          pageSize={data?.pageSize ?? pageSize}
          totalCount={data?.totalCount ?? 0}
          totalPages={data?.totalPages ?? 1}
          onPageChange={setPageNumber}
          onPageSizeChange={(size) => {
            setPageSize(size)
            setPageNumber(1)
          }}
        />
      </div>

      {/* Create / Edit Drawer */}
      <Drawer
        open={drawerOpen}
        title={editingVoucher ? `Sửa phiếu nháp ${editingVoucher.voucherCode}` : 'Tạo phiếu nháp mới'}
        description={
          editingVoucher
            ? 'Khi sửa bản nháp chỉ có thể đổi ghi chú và mặt hàng; kho và loại phiếu được khóa.'
            : 'Phiếu mới tạo sẽ ở trạng thái Nháp (Draft) và chưa ảnh hưởng đến tồn kho.'
        }
        onClose={() => setDrawerOpen(false)}
        footer={
          <>
            <button
              type="button"
              onClick={() => setDrawerOpen(false)}
              className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-medium text-[#344054] hover:bg-[#f9fafb]"
            >
              Hủy
            </button>
            <button
              type="submit"
              form="voucher-form"
              disabled={saving}
              className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white hover:bg-[#1d4ed8] disabled:opacity-60"
            >
              {saving ? 'Đang lưu...' : editingVoucher ? 'Lưu thay đổi' : 'Tạo phiếu'}
            </button>
          </>
        }
      >
        <form id="voucher-form" onSubmit={handleSave} className="space-y-5">
          {formError && <Alert variant="error" message={formError} onClose={() => setFormError(null)} />}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">Kho hàng</label>
              <select
                value={formWarehouseId}
                disabled={Boolean(editingVoucher)}
                onChange={(e) => setFormWarehouseId(e.target.value)}
                className="h-10 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] disabled:bg-[#f4f5f7] disabled:text-[#667085]"
              >
                <option value="">-- Chọn kho --</option>
                {warehouses.map((w) => (
                  <option key={w.id} value={w.id}>
                    {w.code} — {w.name}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">Loại phiếu</label>
              <select
                value={formType}
                disabled={Boolean(editingVoucher)}
                onChange={(e) => setFormType(Number(e.target.value) as VoucherTypeValue)}
                className="h-10 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] disabled:bg-[#f4f5f7] disabled:text-[#667085]"
              >
                <option value={VoucherType.Import}>Nhập kho (Import)</option>
                <option value={VoucherType.Export}>Xuất kho (Export)</option>
              </select>
            </div>
          </div>

          <div>
            <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">Ghi chú</label>
            <textarea
              rows={2}
              value={formNote}
              onChange={(e) => setFormNote(e.target.value)}
              placeholder="Ghi chú nội bộ (không bắt buộc)"
              className="w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 py-2 text-[13px] text-[#101828] focus:border-[#1e40af] focus:outline-none"
            />
          </div>

          <div>
            <div className="mb-2 flex items-center justify-between">
              <label className="text-[13px] font-semibold text-[#101828]">Chi tiết mặt hàng</label>
              <button
                type="button"
                onClick={() => setFormItems((prev) => [...prev, { productId: '', quantity: 1 }])}
                className="inline-flex h-8 items-center gap-1 rounded-[6px] bg-[#eef2ff] px-2.5 text-[12px] font-semibold text-[#1e40af] hover:bg-[#e0e7ff]"
              >
                <Plus className="size-3.5" />
                Thêm dòng
              </button>
            </div>

            <div className="space-y-2 rounded-[10px] border border-[#e5e7eb] bg-[#f9fafb] p-3">
              {formItems.map((row, idx) => (
                <div key={idx} className="flex min-w-0 items-center gap-2">
                  <select
                    value={row.productId}
                    onChange={(e) =>
                      setFormItems((prev) =>
                        prev.map((item, i) =>
                          i === idx ? { ...item, productId: e.target.value } : item,
                        ),
                      )
                    }
                    className="h-9 min-w-0 flex-1 truncate rounded-[8px] border border-[#e5e7eb] bg-white px-2.5 text-[13px]"
                  >
                    <option value="">-- Chọn sản phẩm --</option>
                    {products.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.sku} — {p.name} ({p.unit})
                      </option>
                    ))}
                  </select>
                  <input
                    type="number"
                    min={1}
                    value={row.quantity}
                    onChange={(e) =>
                      setFormItems((prev) =>
                        prev.map((item, i) =>
                          i === idx ? { ...item, quantity: Math.max(1, Number(e.target.value) || 1) } : item,
                        ),
                      )
                    }
                    className="h-9 w-24 shrink-0 rounded-[8px] border border-[#e5e7eb] bg-white px-2.5 text-right text-[13px] tabular-nums"
                  />
                  {formItems.length > 1 && (
                    <button
                      type="button"
                      onClick={() => setFormItems((prev) => prev.filter((_, i) => i !== idx))}
                      className="inline-flex size-9 shrink-0 items-center justify-center rounded-[8px] text-[#b42318] hover:bg-[#fef3f2]"
                    >
                      <Trash2 className="size-4" />
                    </button>
                  )}
                </div>
              ))}
            </div>
          </div>
        </form>
      </Drawer>

      {/* Detail Drawer (Read-only) */}
      <Drawer
        open={Boolean(detailVoucher)}
        title={detailVoucher ? `Chi tiết phiếu ${detailVoucher.voucherCode}` : ''}
        description="Chế độ chỉ xem"
        onClose={() => setDetailVoucher(null)}
        footer={
          <button
            type="button"
            onClick={() => setDetailVoucher(null)}
            className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-semibold text-[#1e40af] hover:bg-[#f9fafb]"
          >
            Đóng
          </button>
        }
      >
        {detailVoucher && (
          <div className="space-y-5 text-[13px]">
            <div className="flex flex-wrap items-center gap-2">
              <TypeBadge type={detailVoucher.type} />
              <StatusBadge status={detailVoucher.status} />
            </div>

            <div className="grid grid-cols-2 gap-4 rounded-[10px] border border-[#e5e7eb] bg-[#f9fafb] p-4">
              <div>
                <p className="text-[12px] text-[#667085]">Kho</p>
                <p className="font-semibold text-[#101828]">
                  {detailVoucher.warehouseCode} — {detailVoucher.warehouseName}
                </p>
              </div>
              <div>
                <p className="text-[12px] text-[#667085]">Người tạo</p>
                <p className="font-semibold text-[#101828]">{detailVoucher.creatorUsername}</p>
              </div>
              <div>
                <p className="text-[12px] text-[#667085]">Ngày tạo</p>
                <p className="font-medium text-[#101828] tabular-nums">
                  {formatDateTime(detailVoucher.createdAt)}
                </p>
              </div>
              <div>
                <p className="text-[12px] text-[#667085]">Ngày duyệt</p>
                <p className="font-medium text-[#101828] tabular-nums">
                  {formatDateTime(detailVoucher.approvedAt)}
                </p>
              </div>
            </div>

            {detailVoucher.note && (
              <div>
                <p className="mb-1 text-[12px] font-semibold text-[#475467]">Ghi chú</p>
                <p className="rounded-[8px] border border-[#e5e7eb] bg-white p-3 text-[#101828]">
                  {detailVoucher.note}
                </p>
              </div>
            )}

            {detailVoucher.rejectionReason && (
              <Alert variant="error" title="Lý do từ chối" message={detailVoucher.rejectionReason} />
            )}

            <div className="overflow-hidden rounded-[10px] border border-[#e5e7eb]">
              <table className="w-full text-left text-[13px]">
                <thead className="bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                  <tr>
                    <th className="px-3 py-2">SKU</th>
                    <th className="px-3 py-2">Sản phẩm</th>
                    <th className="px-3 py-2">ĐVT</th>
                    <th className="px-3 py-2 text-right">Số lượng</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#e5e7eb]">
                  {detailVoucher.items.map((item) => (
                    <tr key={item.id}>
                      <td className="px-3 py-2 font-mono text-[12px] text-[#1e40af]">
                        {item.productSku}
                      </td>
                      <td className="px-3 py-2 font-medium text-[#101828]">{item.productName}</td>
                      <td className="px-3 py-2 text-[#475467]">{item.unit}</td>
                      <td className="px-3 py-2 text-right font-semibold tabular-nums">
                        {formatNumber(item.quantity)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </Drawer>

      {/* Delete Confirmation Modal */}
      <Modal
        open={Boolean(deleteTarget)}
        title="Xóa phiếu nháp?"
        description="Hành động này không thể hoàn tác."
        onClose={() => setDeleteTarget(null)}
        footer={
          <>
            <button
              type="button"
              onClick={() => setDeleteTarget(null)}
              className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-medium text-[#344054]"
            >
              Hủy
            </button>
            <button
              type="button"
              disabled={deleting}
              onClick={handleDelete}
              className="h-9 rounded-[8px] bg-[#b42318] px-4 text-[13px] font-semibold text-white hover:bg-[#912018] disabled:opacity-60"
            >
              {deleting ? 'Đang xóa...' : 'Xóa phiếu nháp'}
            </button>
          </>
        }
      >
        <p className="text-[14px] text-[#475467]">
          Bạn có chắc muốn xóa phiếu nháp{' '}
          <span className="font-mono font-semibold text-[#101828]">{deleteTarget?.voucherCode}</span>?
          Các phiếu đã gửi duyệt hoặc đã duyệt sẽ không bị ảnh hưởng.
        </p>
      </Modal>

      {/* Submit Approval & One-Time Link Modal */}
      <Modal
        open={Boolean(submitTarget)}
        title={approvalResult ? 'Liên kết duyệt một lần' : 'Gửi duyệt phiếu'}
        description={
          approvalResult
            ? 'Gửi liên kết bảo mật này cho Kế toán. Liên kết chỉ dùng được 1 lần duy nhất.'
            : `Phiếu ${submitTarget?.voucherCode ?? ''} sẽ chuyển sang trạng thái Chờ duyệt.`
        }
        onClose={() => {
          setSubmitTarget(null)
          setApprovalResult(null)
        }}
        footer={
          approvalResult ? (
            <button
              type="button"
              onClick={() => {
                setSubmitTarget(null)
                setApprovalResult(null)
              }}
              className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white"
            >
              Hoàn tất
            </button>
          ) : (
            <>
              <button
                type="button"
                onClick={() => setSubmitTarget(null)}
                className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-medium text-[#344054]"
              >
                Hủy
              </button>
              <button
                type="submit"
                form="submit-approval-form"
                disabled={submittingApproval}
                className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white disabled:opacity-60"
              >
                {submittingApproval ? 'Đang gửi...' : 'Gửi duyệt'}
              </button>
            </>
          )
        }
      >
        {approvalResult ? (
          <div className="space-y-4 text-[13px]">
            <Alert
              variant="success"
              title="Đã phát hành token duyệt 1 lần"
              message={`Hết hạn lúc ${formatDateTime(approvalResult.expiresAt)}. Mỗi liên kết chỉ có thể sử dụng một lần duy nhất.`}
            />
            <div>
              <label className="mb-1.5 block text-[12px] font-semibold text-[#475467]">
                Đường dẫn duyệt một lần
              </label>
              <div className="flex items-center gap-2">
                <input
                  readOnly
                  value={approvalResult.approvalLink}
                  className="h-10 flex-1 rounded-[8px] border border-[#e5e7eb] bg-[#f9fafb] px-3 font-mono text-[12px] text-[#101828]"
                />
                <button
                  type="button"
                  onClick={() => handleCopyLink(approvalResult.approvalLink)}
                  className="inline-flex h-10 items-center gap-1.5 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] font-semibold text-[#1e40af] hover:bg-[#eef2ff]"
                >
                  <Copy className="size-4" />
                  {copied ? 'Đã copy' : 'Copy'}
                </button>
              </div>
            </div>
          </div>
        ) : (
          <form id="submit-approval-form" onSubmit={handleSubmitApproval} className="space-y-4">
            <div>
              <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">
                Email Kế toán
              </label>
              <input
                type="email"
                required
                value={accountantEmail}
                onChange={(e) => setAccountantEmail(e.target.value)}
                className="h-10 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
              />
            </div>
            <p className="rounded-[8px] border border-[#e5e7eb] bg-[#f9fafb] px-3 py-2.5 text-[12px] text-[#475467]">
              Sau khi gửi, hệ thống sẽ tạo liên kết duyệt một lần trên màn hình để bạn sao chép gửi
              cho Kế toán và đồng thời ghi nhật ký hệ thống tại máy chủ.
            </p>
          </form>
        )}
      </Modal>
    </div>
  )
}
