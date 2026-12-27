import { useCallback, useEffect, useState } from 'react'
import { ApiError, apiRequest, buildQueryString } from '../lib/api'
import {
  VoucherStatus,
  VoucherType,
  formatCurrencyVnd,
  formatDateTime,
  formatNumber,
  type InventorySummaryReportItem,
  type PagedResult,
  type VoucherHistoryReportItem,
  type Warehouse,
} from '../types/api'
import { Alert, Pagination, SearchInput, StatusBadge, TypeBadge } from '../components/ui'

type TabKey = 'summary' | 'history'

export function ReportsPage() {
  const [tab, setTab] = useState<TabKey>('summary')
  const [warehouses, setWarehouses] = useState<Warehouse[]>([])
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  // Summary state
  const [summaryData, setSummaryData] = useState<PagedResult<InventorySummaryReportItem> | null>(
    null,
  )
  const [summaryWarehouseId, setSummaryWarehouseId] = useState('')
  const [summaryKeyword, setSummaryKeyword] = useState('')
  const [summaryPage, setSummaryPage] = useState(1)
  const [summaryPageSize, setSummaryPageSize] = useState(10)

  // History state
  const [historyData, setHistoryData] = useState<PagedResult<VoucherHistoryReportItem> | null>(null)
  const [historyWarehouseId, setHistoryWarehouseId] = useState('')
  const [historyType, setHistoryType] = useState('')
  const [historyStatus, setHistoryStatus] = useState('')
  const [fromDate, setFromDate] = useState('')
  const [toDate, setToDate] = useState('')
  const [historyKeyword, setHistoryKeyword] = useState('')
  const [historyPage, setHistoryPage] = useState(1)
  const [historyPageSize, setHistoryPageSize] = useState(10)

  useEffect(() => {
    apiRequest<PagedResult<Warehouse>>('/api/warehouses?pageNumber=1&pageSize=50')
      .then((res) => setWarehouses(res.items))
      .catch(() => {})
  }, [])

  const loadSummary = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const qs = buildQueryString({
        warehouseId: summaryWarehouseId || undefined,
        keyword: summaryKeyword.trim() || undefined,
        sortBy: 'warehousecode',
        pageNumber: summaryPage,
        pageSize: summaryPageSize,
      })
      const res = await apiRequest<PagedResult<InventorySummaryReportItem>>(
        `/api/inventory/reports/summary${qs}`,
      )
      setSummaryData(res)
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Không thể tải báo cáo tổng hợp.')
    } finally {
      setLoading(false)
    }
  }, [summaryWarehouseId, summaryKeyword, summaryPage, summaryPageSize])

  const loadHistory = useCallback(async () => {
    setLoading(true)
    setError(null)
    try {
      const qs = buildQueryString({
        warehouseId: historyWarehouseId || undefined,
        type: historyType || undefined,
        status: historyStatus || undefined,
        fromDate: fromDate ? new Date(fromDate).toISOString() : undefined,
        toDate: toDate ? new Date(`${toDate}T23:59:59Z`).toISOString() : undefined,
        keyword: historyKeyword.trim() || undefined,
        sortBy: 'createdat',
        sortDescending: true,
        pageNumber: historyPage,
        pageSize: historyPageSize,
      })
      const res = await apiRequest<PagedResult<VoucherHistoryReportItem>>(
        `/api/inventory/reports/history${qs}`,
      )
      setHistoryData(res)
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Không thể tải lịch sử nhập/xuất.')
    } finally {
      setLoading(false)
    }
  }, [
    historyWarehouseId,
    historyType,
    historyStatus,
    fromDate,
    toDate,
    historyKeyword,
    historyPage,
    historyPageSize,
  ])

  useEffect(() => {
    const timer = setTimeout(() => {
      if (tab === 'summary') void loadSummary()
      else void loadHistory()
    }, 200)
    return () => clearTimeout(timer)
  }, [tab, loadSummary, loadHistory])

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-[24px] font-bold tracking-tight text-[#101828]">Báo cáo nhập / xuất</h1>
        <p className="mt-1 text-[14px] text-[#475467]">
          Thống kê tổng hợp tồn kho và lịch sử phiếu nhập/xuất theo từng kho và thời gian.
        </p>
      </div>

      {/* Tabs */}
      <div className="inline-flex rounded-[8px] border border-[#e5e7eb] bg-white p-1">
        <button
          type="button"
          onClick={() => setTab('summary')}
          className={`h-9 rounded-[6px] px-4 text-[13px] font-semibold transition ${
            tab === 'summary'
              ? 'bg-[#eef2ff] text-[#1e40af]'
              : 'text-[#475467] hover:text-[#101828]'
          }`}
        >
          Tổng hợp tồn kho
        </button>
        <button
          type="button"
          onClick={() => setTab('history')}
          className={`h-9 rounded-[6px] px-4 text-[13px] font-semibold transition ${
            tab === 'history'
              ? 'bg-[#eef2ff] text-[#1e40af]'
              : 'text-[#475467] hover:text-[#101828]'
          }`}
        >
          Lịch sử phiếu nhập/xuất
        </button>
      </div>

      {error && <Alert variant="error" message={error} onClose={() => setError(null)} />}

      {tab === 'summary' ? (
        <>
          <div className="flex flex-wrap items-center gap-3">
            <SearchInput
              value={summaryKeyword}
              onChange={(v) => {
                setSummaryKeyword(v)
                setSummaryPage(1)
              }}
              placeholder="Tìm mã hoặc tên kho"
              className="w-full sm:w-[280px]"
            />
            <select
              value={summaryWarehouseId}
              onChange={(e) => {
                setSummaryWarehouseId(e.target.value)
                setSummaryPage(1)
              }}
              className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
            >
              <option value="">Tất cả kho</option>
              {warehouses.map((w) => (
                <option key={w.id} value={w.id}>
                  {w.code} — {w.name}
                </option>
              ))}
            </select>
          </div>

          <div className="overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white">
            <div className="overflow-x-auto">
              <table className="w-full min-w-[700px] text-left text-[13px]">
                <thead>
                  <tr className="h-10 border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                    <th className="px-4">Mã kho</th>
                    <th className="px-4">Tên kho</th>
                    <th className="px-4 text-right">Số mặt hàng</th>
                    <th className="px-4 text-right">Tổng số lượng</th>
                    <th className="px-4 text-right">Tổng giá trị tồn kho</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#e5e7eb]">
                  {loading ? (
                    <tr>
                      <td colSpan={5} className="px-4 py-10 text-center text-[#667085]">
                        Đang tải báo cáo...
                      </td>
                    </tr>
                  ) : !summaryData || summaryData.items.length === 0 ? (
                    <tr>
                      <td colSpan={5} className="px-4 py-10 text-center text-[#667085]">
                        Không có dữ liệu phù hợp.
                      </td>
                    </tr>
                  ) : (
                    summaryData.items.map((row) => (
                      <tr key={row.warehouseId} className="h-12 hover:bg-[#f9fafb]">
                        <td className="px-4 font-mono text-[12px] font-semibold text-[#1e40af]">
                          {row.warehouseCode}
                        </td>
                        <td className="px-4 font-medium text-[#101828]">{row.warehouseName}</td>
                        <td className="px-4 text-right tabular-nums">
                          {formatNumber(row.productCount)}
                        </td>
                        <td className="px-4 text-right font-medium tabular-nums">
                          {formatNumber(row.totalQuantity)}
                        </td>
                        <td className="px-4 text-right font-semibold text-[#101828] tabular-nums">
                          {formatCurrencyVnd(row.totalStockValue)}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
            <Pagination
              pageNumber={summaryData?.pageNumber ?? summaryPage}
              pageSize={summaryData?.pageSize ?? summaryPageSize}
              totalCount={summaryData?.totalCount ?? 0}
              totalPages={summaryData?.totalPages ?? 1}
              onPageChange={setSummaryPage}
              onPageSizeChange={(size) => {
                setSummaryPageSize(size)
                setSummaryPage(1)
              }}
            />
          </div>
        </>
      ) : (
        <>
          <div className="flex flex-wrap items-center gap-3">
            <SearchInput
              value={historyKeyword}
              onChange={(v) => {
                setHistoryKeyword(v)
                setHistoryPage(1)
              }}
              placeholder="Tìm mã phiếu hoặc kho"
              className="w-full sm:w-[240px]"
            />
            <select
              value={historyWarehouseId}
              onChange={(e) => {
                setHistoryWarehouseId(e.target.value)
                setHistoryPage(1)
              }}
              className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
            >
              <option value="">Tất cả kho</option>
              {warehouses.map((w) => (
                <option key={w.id} value={w.id}>
                  {w.code} — {w.name}
                </option>
              ))}
            </select>
            <select
              value={historyType}
              onChange={(e) => {
                setHistoryType(e.target.value)
                setHistoryPage(1)
              }}
              className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
            >
              <option value="">Tất cả loại</option>
              <option value={VoucherType.Import}>Nhập kho</option>
              <option value={VoucherType.Export}>Xuất kho</option>
            </select>
            <select
              value={historyStatus}
              onChange={(e) => {
                setHistoryStatus(e.target.value)
                setHistoryPage(1)
              }}
              className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
            >
              <option value="">Tất cả trạng thái</option>
              <option value={VoucherStatus.Draft}>Nháp</option>
              <option value={VoucherStatus.PendingApproval}>Chờ duyệt</option>
              <option value={VoucherStatus.Approved}>Đã duyệt</option>
              <option value={VoucherStatus.Rejected}>Từ chối</option>
            </select>
            <input
              type="date"
              value={fromDate}
              onChange={(e) => {
                setFromDate(e.target.value)
                setHistoryPage(1)
              }}
              className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
              aria-label="Từ ngày"
            />
            <input
              type="date"
              value={toDate}
              onChange={(e) => {
                setToDate(e.target.value)
                setHistoryPage(1)
              }}
              className="h-10 rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
              aria-label="Đến ngày"
            />
          </div>

          <div className="overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white">
            <div className="overflow-x-auto">
              <table className="w-full min-w-[880px] text-left text-[13px]">
                <thead>
                  <tr className="h-10 border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                    <th className="px-4">Mã phiếu</th>
                    <th className="px-4">Kho</th>
                    <th className="px-4">Loại</th>
                    <th className="px-4">Trạng thái</th>
                    <th className="px-4 text-right">Số mặt hàng</th>
                    <th className="px-4 text-right">Tổng SL</th>
                    <th className="px-4">Ngày tạo</th>
                    <th className="px-4">Ngày duyệt</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#e5e7eb]">
                  {loading ? (
                    <tr>
                      <td colSpan={8} className="px-4 py-10 text-center text-[#667085]">
                        Đang tải lịch sử...
                      </td>
                    </tr>
                  ) : !historyData || historyData.items.length === 0 ? (
                    <tr>
                      <td colSpan={8} className="px-4 py-10 text-center text-[#667085]">
                        Không có dữ liệu phù hợp.
                      </td>
                    </tr>
                  ) : (
                    historyData.items.map((row) => (
                      <tr key={row.voucherId} className="h-12 hover:bg-[#f9fafb]">
                        <td className="px-4 font-mono text-[12px] font-semibold text-[#1e40af]">
                          {row.voucherCode}
                        </td>
                        <td className="px-4 text-[#475467]">
                          <span className="font-medium text-[#101828]">{row.warehouseCode}</span>
                          {' — '}
                          {row.warehouseName}
                        </td>
                        <td className="px-4">
                          <TypeBadge type={row.type} />
                        </td>
                        <td className="px-4">
                          <StatusBadge status={row.status} />
                        </td>
                        <td className="px-4 text-right tabular-nums">
                          {formatNumber(row.totalItems)}
                        </td>
                        <td className="px-4 text-right font-semibold tabular-nums">
                          {formatNumber(row.totalQuantity)}
                        </td>
                        <td className="px-4 text-[#667085] tabular-nums">
                          {formatDateTime(row.createdAt)}
                        </td>
                        <td className="px-4 text-[#667085] tabular-nums">
                          {formatDateTime(row.approvedAt)}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
            <Pagination
              pageNumber={historyData?.pageNumber ?? historyPage}
              pageSize={historyData?.pageSize ?? historyPageSize}
              totalCount={historyData?.totalCount ?? 0}
              totalPages={historyData?.totalPages ?? 1}
              onPageChange={setHistoryPage}
              onPageSizeChange={(size) => {
                setHistoryPageSize(size)
                setHistoryPage(1)
              }}
            />
          </div>
        </>
      )}
    </div>
  )
}
