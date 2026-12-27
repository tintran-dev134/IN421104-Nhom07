import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Plus, Power, UserCog, Warehouse as WarehouseIcon } from 'lucide-react'
import { ApiError, apiRequest, buildQueryString } from '../lib/api'
import {
  UserRole,
  type PagedResult,
  type UserItem,
  type UserRoleValue,
  type Warehouse,
} from '../types/api'
import { ActiveBadge, Alert, Modal, Pagination, RoleBadge, SearchInput } from '../components/ui'

export function UsersPage() {
  const [data, setData] = useState<PagedResult<UserItem> | null>(null)
  const [warehouses, setWarehouses] = useState<Warehouse[]>([])
  const [loading, setLoading] = useState(true)
  const [keyword, setKeyword] = useState('')
  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(10)
  const [feedback, setFeedback] = useState<{ variant: 'error' | 'success'; message: string } | null>(
    null,
  )

  // Create user modal
  const [createOpen, setCreateOpen] = useState(false)
  const [username, setUsername] = useState('')
  const [email, setEmail] = useState('')
  const [fullName, setFullName] = useState('')
  const [password, setPassword] = useState('')
  const [role, setRole] = useState<UserRoleValue>(UserRole.Staff)
  const [createError, setCreateError] = useState<string | null>(null)
  const [creating, setCreating] = useState(false)

  // Assign warehouses modal
  const [assignTarget, setAssignTarget] = useState<UserItem | null>(null)
  const [selectedWarehouseIds, setSelectedWarehouseIds] = useState<string[]>([])
  const [assigning, setAssigning] = useState(false)

  // Change role modal
  const [roleTarget, setRoleTarget] = useState<UserItem | null>(null)
  const [nextRole, setNextRole] = useState<UserRoleValue>(UserRole.Staff)
  const [updatingRole, setUpdatingRole] = useState(false)

  useEffect(() => {
    apiRequest<PagedResult<Warehouse>>('/api/warehouses?pageNumber=1&pageSize=50')
      .then((res) => setWarehouses(res.items))
      .catch(() => {})
  }, [])

  const loadUsers = useCallback(async () => {
    setLoading(true)
    try {
      const qs = buildQueryString({
        keyword: keyword.trim() || undefined,
        pageNumber,
        pageSize,
      })
      const res = await apiRequest<PagedResult<UserItem>>(`/api/users${qs}`)
      setData(res)
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể tải danh sách tài khoản.',
      })
    } finally {
      setLoading(false)
    }
  }, [keyword, pageNumber, pageSize])

  useEffect(() => {
    const timer = setTimeout(() => void loadUsers(), 200)
    return () => clearTimeout(timer)
  }, [loadUsers])

  const handleCreateUser = async (e: FormEvent) => {
    e.preventDefault()
    setCreateError(null)
    setCreating(true)
    try {
      await apiRequest('/api/users', {
        method: 'POST',
        body: {
          username: username.trim(),
          email: email.trim(),
          fullName: fullName.trim(),
          password,
          role,
        },
      })
      setCreateOpen(false)
      setUsername('')
      setEmail('')
      setFullName('')
      setPassword('')
      setFeedback({ variant: 'success', message: 'Đã tạo tài khoản mới thành công.' })
      await loadUsers()
    } catch (err) {
      setCreateError(err instanceof ApiError ? err.detail : 'Không thể tạo tài khoản.')
    } finally {
      setCreating(false)
    }
  }

  const openAssign = (u: UserItem) => {
    setAssignTarget(u)
    setSelectedWarehouseIds(u.warehouseIds)
  }

  const handleAssignWarehouses = async () => {
    if (!assignTarget) return
    setAssigning(true)
    try {
      await apiRequest(`/api/users/${assignTarget.id}/warehouses`, {
        method: 'PUT',
        body: { warehouseIds: selectedWarehouseIds },
      })
      setFeedback({
        variant: 'success',
        message: `Đã cập nhật phân quyền kho cho ${assignTarget.username}.`,
      })
      setAssignTarget(null)
      await loadUsers()
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể gán kho.',
      })
      setAssignTarget(null)
    } finally {
      setAssigning(false)
    }
  }

  const openRoleModal = (u: UserItem) => {
    setRoleTarget(u)
    setNextRole(u.role)
  }

  const handleUpdateRole = async () => {
    if (!roleTarget) return
    setUpdatingRole(true)
    try {
      await apiRequest(`/api/users/${roleTarget.id}/role`, {
        method: 'PATCH',
        body: { role: nextRole },
      })
      setFeedback({
        variant: 'success',
        message: `Đã cập nhật vai trò cho ${roleTarget.fullName}.`,
      })
      setRoleTarget(null)
      await loadUsers()
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể đổi vai trò.',
      })
      setRoleTarget(null)
    } finally {
      setUpdatingRole(false)
    }
  }

  const toggleStatus = async (u: UserItem) => {
    try {
      await apiRequest(`/api/users/${u.id}/status`, {
        method: 'PATCH',
        body: { isActive: !u.isActive },
      })
      await loadUsers()
    } catch (err) {
      setFeedback({
        variant: 'error',
        message: err instanceof ApiError ? err.detail : 'Không thể cập nhật trạng thái user.',
      })
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-[24px] font-bold tracking-tight text-[#101828]">
            Tài khoản & Phân quyền kho
          </h1>
          <p className="mt-1 text-[14px] text-[#475467]">
            Quản lý tài khoản theo vai trò (Quản lý, Thủ kho, Kế toán) và phân công kho phụ trách.
          </p>
        </div>
        <button
          type="button"
          onClick={() => {
            setCreateError(null)
            setCreateOpen(true)
          }}
          className="inline-flex h-10 items-center gap-2 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white hover:bg-[#1d4ed8]"
        >
          <Plus className="size-4" />
          Tạo tài khoản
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
        placeholder="Tìm theo username, email hoặc họ tên"
        className="w-full sm:w-[320px]"
      />

      <div className="overflow-hidden rounded-[12px] border border-[#e5e7eb] bg-white">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[820px] text-left text-[13px]">
            <thead>
              <tr className="h-10 border-b border-[#e5e7eb] bg-[#f9fafb] text-[12px] font-semibold text-[#475467]">
                <th className="px-4">Username</th>
                <th className="px-4">Họ tên</th>
                <th className="px-4">Email</th>
                <th className="px-4">Vai trò</th>
                <th className="px-4">Kho phụ trách</th>
                <th className="px-4">Trạng thái</th>
                <th className="px-4 text-right">Thao tác</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#e5e7eb]">
              {loading ? (
                <tr>
                  <td colSpan={7} className="px-4 py-10 text-center text-[#667085]">
                    Đang tải danh sách tài khoản...
                  </td>
                </tr>
              ) : !data || data.items.length === 0 ? (
                <tr>
                  <td colSpan={7} className="px-4 py-10 text-center text-[#667085]">
                    Không tìm thấy tài khoản nào.
                  </td>
                </tr>
              ) : (
                data.items.map((u) => (
                  <tr key={u.id} className="h-12 hover:bg-[#f9fafb]">
                    <td className="px-4 font-mono text-[12px] font-semibold text-[#1e40af]">
                      {u.username}
                    </td>
                    <td className="px-4 font-medium text-[#101828]">{u.fullName}</td>
                    <td className="px-4 text-[#475467]">{u.email}</td>
                    <td className="px-4">
                      <RoleBadge role={u.role} />
                    </td>
                    <td className="px-4 text-[#475467]">
                      {u.role === UserRole.Manager
                        ? 'Tất cả kho'
                        : `${u.warehouseIds.length} kho được gán`}
                    </td>
                    <td className="px-4">
                      <ActiveBadge isActive={u.isActive} />
                    </td>
                    <td className="px-4">
                      <div className="flex items-center justify-end gap-1">
                        {u.role === UserRole.Staff && (
                          <button
                            type="button"
                            onClick={() => openAssign(u)}
                            className="inline-flex h-8 items-center gap-1 rounded-[6px] border border-[#e5e7eb] bg-white px-2.5 text-[12px] font-medium text-[#1e40af] hover:bg-[#eef2ff]"
                            title="Gán kho phụ trách"
                          >
                            <WarehouseIcon className="size-3.5" />
                            Gán kho
                          </button>
                        )}
                        <button
                          type="button"
                          onClick={() => openRoleModal(u)}
                          className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#eef2ff] hover:text-[#1e40af]"
                          title="Đổi vai trò"
                        >
                          <UserCog className="size-4" />
                        </button>
                        <button
                          type="button"
                          onClick={() => toggleStatus(u)}
                          className="inline-flex size-8 items-center justify-center rounded-[6px] text-[#475467] hover:bg-[#f4f5f7] hover:text-[#101828]"
                          title={u.isActive ? 'Khóa tài khoản' : 'Mở khóa'}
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

      {/* Create User Modal */}
      <Modal
        open={createOpen}
        title="Tạo tài khoản mới"
        onClose={() => setCreateOpen(false)}
        footer={
          <>
            <button
              type="button"
              onClick={() => setCreateOpen(false)}
              className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-medium text-[#344054]"
            >
              Hủy
            </button>
            <button
              type="submit"
              form="create-user-form"
              disabled={creating}
              className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white disabled:opacity-60"
            >
              {creating ? 'Đang tạo...' : 'Tạo tài khoản'}
            </button>
          </>
        }
      >
        <form id="create-user-form" onSubmit={handleCreateUser} className="space-y-4">
          {createError && (
            <Alert variant="error" message={createError} onClose={() => setCreateError(null)} />
          )}
          <div className="grid grid-cols-2 gap-4">
            <div>
              <label className="mb-1.5 block text-[13px] font-semibold">Username</label>
              <input
                required
                minLength={3}
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
              />
            </div>
            <div>
              <label className="mb-1.5 block text-[13px] font-semibold">Vai trò</label>
              <select
                value={role}
                onChange={(e) => setRole(Number(e.target.value) as UserRoleValue)}
                className="h-10 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px]"
              >
                <option value={UserRole.Staff}>Staff (Thủ kho)</option>
                <option value={UserRole.Accountant}>Accountant (Kế toán)</option>
                <option value={UserRole.Manager}>Manager (Quản lý)</option>
              </select>
            </div>
          </div>
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold">Họ tên</label>
            <input
              required
              minLength={2}
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold">Email</label>
            <input
              type="email"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
            />
          </div>
          <div>
            <label className="mb-1.5 block text-[13px] font-semibold">
              Mật khẩu (tối thiểu 8 ký tự)
            </label>
            <input
              type="password"
              required
              minLength={8}
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="h-10 w-full rounded-[8px] border border-[#e5e7eb] px-3 text-[13px]"
            />
          </div>
        </form>
      </Modal>

      {/* Assign Warehouses Modal */}
      <Modal
        open={Boolean(assignTarget)}
        title={`Gán kho cho ${assignTarget?.username ?? ''}`}
        description="Thủ kho chỉ được xem và thao tác trên các kho được phân công."
        onClose={() => setAssignTarget(null)}
        footer={
          <>
            <button
              type="button"
              onClick={() => setAssignTarget(null)}
              className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-medium text-[#344054]"
            >
              Hủy
            </button>
            <button
              type="button"
              disabled={assigning}
              onClick={handleAssignWarehouses}
              className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white disabled:opacity-60"
            >
              {assigning ? 'Đang lưu...' : 'Lưu phân quyền'}
            </button>
          </>
        }
      >
        <div className="space-y-2">
          {warehouses.map((w) => {
            const checked = selectedWarehouseIds.includes(w.id)
            return (
              <label
                key={w.id}
                className="flex cursor-pointer items-center gap-3 rounded-[8px] border border-[#e5e7eb] px-3 py-2.5 hover:bg-[#f9fafb]"
              >
                <input
                  type="checkbox"
                  checked={checked}
                  onChange={(e) =>
                    setSelectedWarehouseIds((prev) =>
                      e.target.checked ? [...prev, w.id] : prev.filter((id) => id !== w.id),
                    )
                  }
                  className="size-4 accent-[#1e40af]"
                />
                <div className="min-w-0">
                  <p className="text-[13px] font-semibold text-[#101828]">
                    {w.code} — {w.name}
                  </p>
                  <p className="truncate text-[12px] text-[#667085]">{w.address}</p>
                </div>
              </label>
            )
          })}
        </div>
      </Modal>

      {/* Change Role Modal */}
      <Modal
        open={Boolean(roleTarget)}
        title={`Đổi vai trò — ${roleTarget?.fullName ?? ''}`}
        description="Chọn vai trò mới cho tài khoản."
        onClose={() => setRoleTarget(null)}
        footer={
          <>
            <button
              type="button"
              onClick={() => setRoleTarget(null)}
              className="h-9 rounded-[8px] border border-[#e5e7eb] bg-white px-4 text-[13px] font-medium text-[#344054]"
            >
              Hủy
            </button>
            <button
              type="button"
              disabled={updatingRole}
              onClick={handleUpdateRole}
              className="h-9 rounded-[8px] bg-[#1e40af] px-4 text-[13px] font-semibold text-white disabled:opacity-60"
            >
              {updatingRole ? 'Đang lưu...' : 'Lưu vai trò'}
            </button>
          </>
        }
      >
        <div className="space-y-2">
          <select
            value={nextRole}
            onChange={(e) => setNextRole(Number(e.target.value) as UserRoleValue)}
            className="h-10 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[13px] font-medium text-[#101828]"
          >
            <option value={UserRole.Staff}>Thủ kho (Staff)</option>
            <option value={UserRole.Accountant}>Kế toán (Accountant)</option>
            <option value={UserRole.Manager}>Quản lý (Manager)</option>
          </select>
        </div>
      </Modal>
    </div>
  )
}
