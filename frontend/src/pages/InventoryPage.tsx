import { useCallback, useEffect, useState } from 'react'
import { ArrowUpDown, Layers, Package, Wallet, Warehouse as WarehouseIcon } from 'lucide-react'
import { useAuth } from '../context/AuthContext'
import { ApiError, apiRequest, buildQueryString } from '../lib/api'
import {
  formatCurrencyVnd,
  formatDateTime,
  formatNumber,
  type InventorySummaryReportItem,
  type PagedResult,
  type Warehouse,
  type WarehouseStock,
} from '../types/api'
import { Alert, Pagination, SearchInput } from '../components/ui'

export function InventoryPage() {
  const { isManager, isAccountant } = useAuth()
  const canViewSummary = isManager || isAccountant

  const [warehouses, setWarehouses] = useState<Warehouse[]>([])
  const [data, setData] = useState<PagedResult<WarehouseStock> | null>(null)
  const [summaryTotals, setSummaryTotals] = useState<{
    totalQuantity: number
    totalStockValue: number
  } | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const [warehouseId, setWarehouseId] = useState('')
  const [keyword, setKeyword] = useState('')
  const [sortBy, setSortBy] = useState('productsku')
  const [sortDescending, setSortDescending] = useState(false)
  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(10)

  useEffect(() => {
    apiRequest<PagedResult<Warehouse>>('/api/warehouses?pageNumber=1&pageSize=50')
      .then((res) => setWarehouses(res.items))
      .catch(() => {})
  }, [])

  useEffect(() => {
    if (!canViewSummary) {
      setSummaryTotals(null)
      return
    }
    const qs = buildQueryString({
      warehouseId: warehouseId || undefined,
      pageNumber: 1,
      pageSize: 50,
    })
    apiRequest<PagedResult<InventorySummaryReportItem>>(`/api/inventory/reports/summary${qs}`)
      .then((res) => {
        setSummaryTotals({
          totalQuantity: res.items.reduce((sum, item) => sum + item.totalQuantity, 0),
          totalStockValue: res.items.reduce((sum, item) => sum + item.totalStockValue, 0),
        })
      })
      .catch(() => setSummaryTotals(null))
  }, [canViewSummary, warehouseId])

  const loadStocks = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const qs = buildQueryString({
        warehouseId: warehouseId || undefined,
        keyword: keyword.trim() || undefined,
        sortBy,
        sortDescending,
        pageNumber,
        pageSize,
      })
      const res = await apiRequest<PagedResult<WarehouseStock>>(`/api/inventory${qs}`)
      setData(res)
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Không thể tải dữ liệu tồn kho.')
    } finally {
      setLoading(false)
    }
  }, [warehouseId, keyword, sortBy, sortDescending, pageNumber, pageSize])

  useEffect(() => {
    const timer = setTimeout(() => {
      void loadStocks()
    }, 200)
    return () => clearTimeout(timer)
  }, [loadStocks])

  const handleSort = (column: string) => {
    if (sortBy === column) {
      setSortDescending((prev) => !prev)
    } else {
      setSortBy(column)
      setSortDescending(false)
    }
    setPageNumber(1)
  }

  const pageTotalQty = data?.items.reduce((sum, item) => sum + item.quantity, 0) ?? 0
  const distinctWarehousesOnPage = new Set(data?.items.map((i) => i.warehouseId)).size

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-[24px] font-bold tracking-tight text-[#101828]">Tồn kho</h1>
        <p className="mt-1 text-[14px] text-[#475467]">
          Theo dõi số lượng hàng tồn theo từng kho và mã SKU.
        </p>
      </div>

      {/* KPI Row */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <div className="rounded-[12px] border border-[#e5e7eb] bg-white p-5">
          <div className="flex items-center justify-between text-[#475467]">
            <span className="text-[13px] font-medium">
              {canViewSummary ? 'Tổng tồn kho' : 'Tổng số lượng (trang này)'}
            </span>
            <Layers className="size-[18px] text-[#1e40af]" />
          </div>
          <p className="mt-3 text-[28px] font-bold text-[#101828] tabular-nums">
            {formatNumber(summaryTotals ? summaryTotals.totalQuantity : pageTotalQty)}
          </p>
        </div>
        {canViewSummary ? (
          <div className="rounded-[12px] border border-[#e5e7eb] bg-white p-5">
            <div className="flex items-center justify-between text-[#475467]">
              <span className="text-[13px] font-medium">Tổng giá trị tồn kho</span>
              <Wallet className="size-[18px] text-[#1e40af]" />
            </div>
            <p className="mt-3 text-[24px] font-bold text-[#101828] tabular-nums">
              {formatCurrencyVnd(summaryTotals?.totalStockValue ?? 0)}
            </p>
          </div>
        ) : (
          <div className="rounded-[12px] border border-[#e5e7eb] bg-white p-5">
            <div className="flex items-center justify-between text-[#475467]">
              <span className="text-[13px] font-medium">Kho hiển thị</span>
              <WarehouseIcon className="size-[18px] text-[#1e40af]" />
            </div>
            <p className="mt-3 text-[28px] font-bold text-[#101828] tabular-nums">
              {formatNumber(distinctWarehousesOnPage || warehouses.length)}
            </p>
          </div>
        )}
        <div className="rounded-[12px] border border-[#e5e7eb] bg-white p-5">
          <div className="flex items-center justify-between text-[#475467]">
            <span className="text-[13px] font-medium">Tổng dòng tồn kho</span>
            <Package className="size-[18px] text-[#1e40af]" />
          </div>
          <p className="mt-3 text-[28px] font-bold text-[#101828] tabular-nums">
            {formatNumber(data?.totalCount ?? 0)}
          </p>
        </div>
      </div>

      {error && <Alert variant="error" message={error} onClose={() => setError(null)} />}

      {/* Filter Bar */}
      <div className="flex flex-wrap items-center gap-3">
        <SearchInput
          value={keyword}
          onChange={(v) => {
            setKeyword(v)
            setPageNumber(1)
          }}
          placeholder="Tìm theo SKU hoặc tên sản phẩm"
          className="w-full sm:w-[320px]"
        />
        <select
          value={warehouseId}
          onChange={(e) => {
            setWarehouseId(e.target.value)
            setPageNumber(1)
          }}
          className="h-10 min-w-[200px] rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] font-medium text-[#101828] focus:border-[#1e40af] focus:outline-none"
        >
          <option value="">Tất cả kho</option>
          {warehouses.map((w) => (
            <option key={w.id} value={w.id}>
              {w.code} — {w.name}
            </option>
          ))}
        </select>
      </div>

      {/* Table */}
      <div className="overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[780px] border-collapse text-left text-[13px]">
            <thead>
              <tr className="h-10 border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                <th className="px-4">
                  <button
                    type="button"
                    onClick={() => handleSort('productsku')}
                    className="inline-flex items-center gap-1 hover:text-[#101828]"
                  >
                    SKU
                    <ArrowUpDown className="size-3.5" />
                  </button>
                </th>
                <th className="px-4">
                  <button
                    type="button"
                    onClick={() => handleSort('productname')}
                    className="inline-flex items-center gap-1 hover:text-[#101828]"
                  >
                    Tên sản phẩm
                    <ArrowUpDown className="size-3.5" />
                  </button>
                </th>
                <th className="px-4">Kho</th>
                <th className="px-4">Đơn vị</th>
                <th className="px-4 text-right">
                  <button
                    type="button"
                    onClick={() => handleSort('quantity')}
                    className="inline-flex items-center gap-1 hover:text-[#101828]"
                  >
                    Số lượng tồn
                    <ArrowUpDown className="size-3.5" />
                  </button>
                </th>
                <th className="px-4">Cập nhật lúc</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#e5e7eb]">
              {loading ? (
                <tr>
                  <td colSpan={6} className="px-4 py-10 text-center text-[#667085]">
                    Đang tải dữ liệu tồn kho...
                  </td>
                </tr>
              ) : !data || data.items.length === 0 ? (
                <tr>
                  <td colSpan={6} className="px-4 py-10 text-center text-[#667085]">
                    Không tìm thấy bản ghi tồn kho phù hợp.
                  </td>
                </tr>
              ) : (
                data.items.map((item) => (
                  <tr key={item.id} className="h-12 hover:bg-[#f9fafb]">
                    <td className="px-4 font-mono text-[12px] font-semibold text-[#1e40af]">
                      {item.productSku}
                    </td>
                    <td className="px-4 font-medium text-[#101828]">{item.productName}</td>
                    <td className="px-4 text-[#475467]">
                      <span className="font-medium text-[#101828]">{item.warehouseCode}</span>
                      {' — '}
                      {item.warehouseName}
                    </td>
                    <td className="px-4 text-[#475467]">{item.unit}</td>
                    <td className="px-4 text-right font-semibold text-[#101828] tabular-nums">
                      {formatNumber(item.quantity)}
                    </td>
                    <td className="px-4 text-[#667085] tabular-nums">
                      {formatDateTime(item.updatedAt)}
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
    </div>
  )
}
