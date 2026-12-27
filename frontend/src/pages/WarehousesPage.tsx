import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Pencil, Plus, Power } from 'lucide-react'
import { ApiError, apiRequest, buildQueryString } from '../lib/api'
import { formatDateTime, type PagedResult, type Warehouse } from '../types/api'
import { ActiveBadge, Alert, Modal, Pagination, SearchInput } from '../components/ui'

export function WarehousesPage() {
  const [data, setData] = useState<PagedResult<Warehouse> | null>(null)
  const [loading, setLoading] = useState(true)
  const [keyword, setKeyword] = useState('')
  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(10)
  const [feedback, setFeedback] = useState<{ variant: 'error' | 'success'; message: string } | null>(
    null,
  )

  const [modalOpen, setModalOpen] = useState(false)
  const [editing, setEditing] = useState<Warehouse | null>(null)
  const [code, setCode] = useState('')
  const [name, setName] = useState('')
  const [address, setAddress] = useState('')
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const loadWarehouses = useCallback(async () => {
    setLoading(true)
    try {
      const qs = buildQueryString({
        keyword: keyword.trim() || undefined,
        sortBy: 'code',
        pageNumber,
        pageSize,
      })
      const res = await apiRequest<PagedResult<Warehouse>>(`/api/warehouses${qs}`)
      setData(res)
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể tải danh sách kho.',
      })
    } finally {
      setLoading(false)
    }
  }, [keyword, pageNumber, pageSize])

  useEffect(() => {
    const timer = setTimeout(() => void loadWarehouses(), 200)
    return () => clearTimeout(timer)
  }, [loadWarehouses])

  const openCreate = () => {
    setEditing(null)
    setCode('')
    setName('')
    setAddress('')
    setFormError(null)
    setModalOpen(true)
  }

  const openEdit = (w: Warehouse) => {
    setEditing(w)
    setCode(w.code)
    setName(w.name)
    setAddress(w.address)
    setFormError(null)
    setModalOpen(true)
  }

  const handleSave = async (e: FormEvent) => {
    e.preventDefault()
    setFormError(null)
    setSaving(true)
    try {
      if (editing) {
        await apiRequest(`/api/warehouses/${editing.id}`, {
          method: 'PUT',
          body: { name: name.trim(), address: address.trim() },
        })
        setFeedback({ variant: 'success', message: `Đã cập nhật kho ${editing.code}.` })
      } else {
        await apiRequest('/api/warehouses', {
          method: 'POST',
          body: { code: code.trim().toUpperCase(), name: name.trim(), address: address.trim() },
        })
        setFeedback({ variant: 'success', message: 'Đã tạo kho hàng mới.' })
      }
      setModalOpen(false)
      await loadWarehouses()
    } catch (err) {
      setFormError(err instanceof ApiError ? err.detail : 'Không thể lưu kho hàng.')
    } finally {
      setSaving(false)
    }
  }

  const toggleStatus = async (w: Warehouse) => {
    try {
      await apiRequest(`/api/warehouses/${w.id}/status`, {
        method: 'PATCH',
        body: { isActive: !w.isActive },
      })
      await loadWarehouses()
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể đổi trạng thái kho.',
      })
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-[24px] font-bold tracking-tight text-[#101828]">Kho hàng</h1>
          <p className="mt-1 text-[14px] text-[#475467]">
            Quản lý danh mục kho phục vụ phân quyền và nhập/xuất.
          </p>
        </div>
        <button
          type="button"
          onClick={openCreate}
          className="inline-flex h-10 items-center gap-2 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white hover:bg-[#1d4ed8]"
        >
          <Plus className="size-4" />
          Thêm kho mới
        </button>
      </div>

      {feedback && (
        <Alert
          variant={feedback.variant}
          message={feedback.message}
          onClose={() => setFeedback(null)}
        />
      )}

      <SearchInput
        value={keyword}
        onChange={(v) => {
          setKeyword(v)
          setPageNumber(1)
        }}
        placeholder="Tìm theo mã hoặc tên kho"
        className="w-full sm:w-[320px]"
      />

      <div className="overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[740px] text-left text-[13px]">
            <thead>
              <tr className="h-10 border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                <th className="px-4">Mã kho</th>
                <th className="px-4">Tên kho</th>
                <th className="px-4">Địa chỉ</th>
                <th className="px-4">Trạng thái</th>
                <th className="px-4">Ngày tạo</th>
                <th className="px-4 text-right">Thao tác</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#e5e7eb]">
              {loading ? (
                <tr>
                  <td colSpan={6} className="px-4 py-10 text-center text-[#667085]">
                    Đang tải danh sách kho...
                  </td>
                </tr>
              ) : !data || data.items.length === 0 ? (
                <tr>
                  <td colSpan={6} className="px-4 py-10 text-center text-[#667085]">
                    Chưa có kho hàng nào.
                  </td>
                </tr>
              ) : (
                data.items.map((w) => (
                  <tr key={w.id} className="h-12 hover:bg-[#f9fafb]">
                    <td className="px-4 font-mono text-[12px] font-semibold text-[#1e40af]">
                      {w.code}
                    </td>
                    <td className="px-4 font-medium text-[#101828]">{w.name}</td>
                    <td className="px-4 text-[#475467]">{w.address}</td>
                    <td className="px-4">
                      <ActiveBadge isActive={w.isActive} />
                    </td>
                    <td className="px-4 text-[#667085] tabular-nums">
                      {formatDateTime(w.createdAt)}
                    </td>
                    <td className="px-4">
                      <div className="flex items-center justify-end gap-1">
                        <button
                          type="button"
                          onClick={() => openEdit(w)}
                          className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#eef2ff] hover:text-[#1e40af]"
                          title="Sửa kho"
                        >
                          <Pencil className="size-4" />
                        </button>
                        <button
                          type="button"
                          onClick={() => toggleStatus(w)}
                          className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#f4f5f7] hover:text-[#101828]"
                          title={w.isActive ? 'Ngưng sử dụng' : 'Kích hoạt lại'}
                        >
                          <Power className="size-4" />
                        </button>
                      </div>
                    </td>
                  </tr>
                ))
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

      <Modal
        open={modalOpen}
        title={editing ? `Cập nhật kho ${editing.code}` : 'Thêm kho hàng mới'}
        onClose={() => setModalOpen(false)}
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalOpen(false)}
              className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-medium text-[#344054]"
            >
              Hủy
            </button>
            <button
              type="submit"
              form="warehouse-form"
              disabled={saving}
              className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white disabled:opacity-60"
            >
              {saving ? 'Đang lưu...' : 'Lưu'}
            </button>
          </>
        }
      >
        <form id="warehouse-form" onSubmit={handleSave} className="space-y-4">
          {formError && <Alert variant="error" message={formError} onClose={() => setFormError(null)} />}
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">Mã kho</label>
            <input
              required
              disabled={Boolean(editing)}
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="Ví dụ: WH-DN-01"
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px] disabled:bg-[#f4f5f7]"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">Tên kho</label>
            <input
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Ví dụ: Kho Đà Nẵng"
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">Địa chỉ</label>
            <input
              required
              value={address}
              onChange={(e) => setAddress(e.target.value)}
              placeholder="Nhập địa chỉ kho"
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
            />
          </div>
        </form>
      </Modal>
    </div>
  )
}
