import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Pencil, Plus, Power } from 'lucide-react'
import { ApiError, apiRequest, buildQueryString } from '../lib/api'
import { formatCurrencyVnd, type PagedResult, type Product } from '../types/api'
import { ActiveBadge, Alert, Modal, Pagination, SearchInput } from '../components/ui'

export function ProductsPage() {
  const [data, setData] = useState<PagedResult<Product> | null>(null)
  const [loading, setLoading] = useState(true)
  const [keyword, setKeyword] = useState('')
  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(10)
  const [feedback, setFeedback] = useState<{ variant: 'error' | 'success'; message: string } | null>(
    null,
  )

  const [modalOpen, setModalOpen] = useState(false)
  const [editing, setEditing] = useState<Product | null>(null)
  const [sku, setSku] = useState('')
  const [name, setName] = useState('')
  const [unit, setUnit] = useState('Chiếc')
  const [unitPrice, setUnitPrice] = useState('0')
  const [formError, setFormError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  const loadProducts = useCallback(async () => {
    setLoading(true)
    try {
      const qs = buildQueryString({
        keyword: keyword.trim() || undefined,
        sortBy: 'sku',
        pageNumber,
        pageSize,
      })
      const res = await apiRequest<PagedResult<Product>>(`/api/products${qs}`)
      setData(res)
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể tải danh sách sản phẩm.',
      })
    } finally {
      setLoading(false)
    }
  }, [keyword, pageNumber, pageSize])

  useEffect(() => {
    const timer = setTimeout(() => void loadProducts(), 200)
    return () => clearTimeout(timer)
  }, [loadProducts])

  const openCreate = () => {
    setEditing(null)
    setSku('')
    setName('')
    setUnit('Chiếc')
    setUnitPrice('0')
    setFormError(null)
    setModalOpen(true)
  }

  const openEdit = (p: Product) => {
    setEditing(p)
    setSku(p.sku)
    setName(p.name)
    setUnit(p.unit)
    setUnitPrice(String(p.unitPrice))
    setFormError(null)
    setModalOpen(true)
  }

  const handleSave = async (e: FormEvent) => {
    e.preventDefault()
    setFormError(null)
    const price = Number(unitPrice)
    if (Number.isNaN(price) || price < 0) {
      setFormError('Đơn giá phải lớn hơn hoặc bằng 0.')
      return
    }
    setSaving(true)
    try {
      if (editing) {
        await apiRequest(`/api/products/${editing.id}`, {
          method: 'PUT',
          body: { name: name.trim(), unit: unit.trim(), unitPrice: price },
        })
        setFeedback({ variant: 'success', message: `Đã cập nhật sản phẩm ${editing.sku}.` })
      } else {
        await apiRequest('/api/products', {
          method: 'POST',
          body: {
            sku: sku.trim().toUpperCase(),
            name: name.trim(),
            unit: unit.trim(),
            unitPrice: price,
          },
        })
        setFeedback({ variant: 'success', message: 'Đã thêm sản phẩm mới.' })
      }
      setModalOpen(false)
      await loadProducts()
    } catch (err) {
      setFormError(err instanceof ApiError ? err.detail : 'Không thể lưu sản phẩm.')
    } finally {
      setSaving(false)
    }
  }

  const toggleStatus = async (p: Product) => {
    try {
      await apiRequest(`/api/products/${p.id}/status`, {
        method: 'PATCH',
        body: { isActive: !p.isActive },
      })
      await loadProducts()
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể đổi trạng thái sản phẩm.',
      })
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-[24px] font-bold tracking-tight text-[#101828]">Sản phẩm</h1>
          <p className="mt-1 text-[14px] text-[#475467]">
            Quản lý danh mục mã SKU, đơn vị tính và đơn giá.
          </p>
        </div>
        <button
          type="button"
          onClick={openCreate}
          className="inline-flex h-10 items-center gap-2 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white hover:bg-[#1d4ed8]"
        >
          <Plus className="size-4" />
          Thêm sản phẩm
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
        placeholder="Tìm theo SKU hoặc tên sản phẩm"
        className="w-full sm:w-[320px]"
      />

      <div className="overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[740px] text-left text-[13px]">
            <thead>
              <tr className="h-10 border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                <th className="px-4">SKU</th>
                <th className="px-4">Tên sản phẩm</th>
                <th className="px-4">ĐVT</th>
                <th className="px-4 text-right">Đơn giá</th>
                <th className="px-4">Trạng thái</th>
                <th className="px-4 text-right">Thao tác</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#e5e7eb]">
              {loading ? (
                <tr>
                  <td colSpan={6} className="px-4 py-10 text-center text-[#667085]">
                    Đang tải danh sách sản phẩm...
                  </td>
                </tr>
              ) : !data || data.items.length === 0 ? (
                <tr>
                  <td colSpan={6} className="px-4 py-10 text-center text-[#667085]">
                    Chưa có sản phẩm nào.
                  </td>
                </tr>
              ) : (
                data.items.map((p) => (
                  <tr key={p.id} className="h-12 hover:bg-[#f9fafb]">
                    <td className="px-4 font-mono text-[12px] font-semibold text-[#1e40af]">
                      {p.sku}
                    </td>
                    <td className="px-4 font-medium text-[#101828]">{p.name}</td>
                    <td className="px-4 text-[#475467]">{p.unit}</td>
                    <td className="px-4 text-right font-semibold text-[#101828] tabular-nums">
                      {formatCurrencyVnd(p.unitPrice)}
                    </td>
                    <td className="px-4">
                      <ActiveBadge isActive={p.isActive} />
                    </td>
                    <td className="px-4">
                      <div className="flex items-center justify-end gap-1">
                        <button
                          type="button"
                          onClick={() => openEdit(p)}
                          className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#eef2ff] hover:text-[#1e40af]"
                          title="Sửa sản phẩm"
                        >
                          <Pencil className="size-4" />
                        </button>
                        <button
                          type="button"
                          onClick={() => toggleStatus(p)}
                          className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#f4f5f7] hover:text-[#101828]"
                          title={p.isActive ? 'Ngưng sử dụng' : 'Kích hoạt lại'}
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
        title={editing ? `Cập nhật ${editing.sku}` : 'Thêm sản phẩm mới'}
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
              form="product-form"
              disabled={saving}
              className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white disabled:opacity-60"
            >
              {saving ? 'Đang lưu...' : 'Lưu'}
            </button>
          </>
        }
      >
        <form id="product-form" onSubmit={handleSave} className="space-y-4">
          {formError && <Alert variant="error" message={formError} onClose={() => setFormError(null)} />}
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">Mã SKU</label>
            <input
              required
              disabled={Boolean(editing)}
              value={sku}
              onChange={(e) => setSku(e.target.value)}
              placeholder="Ví dụ: SKU-MON-002"
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px] disabled:bg-[#f4f5f7]"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">
              Tên sản phẩm
            </label>
            <input
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Nhập tên sản phẩm"
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
            />
          </div>
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">
                Đơn vị tính
              </label>
              <input
                required
                value={unit}
                onChange={(e) => setUnit(e.target.value)}
                className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
              />
            </div>
            <div>
              <label className="mb-1.5 block text-[13px] font-semibold text-[#101828]">
                Đơn giá (VNĐ)
              </label>
              <input
                type="number"
                min={0}
                required
                value={unitPrice}
                onChange={(e) => setUnitPrice(e.target.value)}
                className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-right text-[13px] tabular-nums"
              />
            </div>
          </div>
        </form>
      </Modal>
    </div>
  )
}
