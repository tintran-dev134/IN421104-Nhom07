import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import {
  BarChart3,
  Box,
  CheckSquare,
  FileText,
  Layers,
  LogOut,
  Package,
  Users,
  Warehouse,
} from 'lucide-react'
import { useAuth } from '../context/AuthContext'
import { RoleBadge } from './ui'
import { getRoleDisplayVi } from '../types/api'

interface NavItem {
  to: string
  label: string
  icon: typeof Layers
  visible: boolean
}

export function AppLayout() {
  const { user, isManager, isAccountant, logout } = useAuth()
  const navigate = useNavigate()

  const navItems: NavItem[] = [
    { to: '/inventory', label: 'Tồn kho', icon: Layers, visible: true },
    { to: '/vouchers', label: 'Phiếu nhập / xuất', icon: FileText, visible: true },
    {
      to: '/reports',
      label: 'Báo cáo nhập/xuất',
      icon: BarChart3,
      visible: isManager || isAccountant,
    },
    {
      to: '/approval',
      label: 'Duyệt phiếu 1 lần',
      icon: CheckSquare,
      visible: isManager || isAccountant,
    },
    { to: '/warehouses', label: 'Kho hàng', icon: Warehouse, visible: isManager },
    { to: '/products', label: 'Sản phẩm', icon: Package, visible: isManager },
    { to: '/users', label: 'Tài khoản & Phân quyền', icon: Users, visible: isManager },
  ].filter((item) => item.visible)

  const handleLogout = async () => {
    await logout()
    navigate('/login', { replace: true })
  }

  return (
    <div className="flex min-h-screen bg-[#f4f5f7] text-[#101828]">
      {/* Sidebar */}
      <aside className="sticky top-0 flex h-screen w-[232px] shrink-0 flex-col border-r border-[#e5e7eb] bg-white">
        <div className="flex h-[72px] items-center gap-2.5 border-b border-[#e5e7eb] px-5">
          <div className="flex size-9 items-center justify-center rounded-[8px] bg-[#1e40af] text-white">
            <Box className="size-5" />
          </div>
          <div className="min-w-0">
            <p className="text-[18px] leading-6 font-bold tracking-tight text-[#101828]">
              StockHub
            </p>
            <p className="text-[11px] leading-4 text-[#667085]">Quản lý vận hành kho</p>
          </div>
        </div>

        <nav className="flex flex-1 flex-col gap-1 overflow-y-auto px-3 py-4">
          <p className="mb-1 px-2.5 text-[11px] font-semibold tracking-wider text-[#667085] uppercase">
            Điều hướng
          </p>
          {navItems.map((item) => {
            const Icon = item.icon
            return (
              <NavLink
                key={item.to}
                to={item.to}
                className={({ isActive }) =>
                  `flex h-9 items-center gap-2.5 rounded-[8px] px-2.5 text-[13px] font-medium transition ${
                    isActive
                      ? 'bg-[#eef2ff] font-semibold text-[#1e40af]'
                      : 'text-[#475467] hover:bg-[#f9fafb] hover:text-[#101828]'
                  }`
                }
              >
                <Icon className="size-[18px] shrink-0" />
                <span className="truncate">{item.label}</span>
              </NavLink>
            )
          })}
        </nav>

        <div className="border-t border-[#e5e7eb] p-3">
          <div className="mb-2 flex items-center gap-2.5 rounded-[8px] bg-[#f9fafb] px-2.5 py-2">
            <div className="flex size-8 shrink-0 items-center justify-center rounded-full bg-[#eef2ff] text-[12px] font-bold text-[#1e40af]">
              {(user?.fullName || user?.username || 'U').charAt(0).toUpperCase()}
            </div>
            <div className="min-w-0 flex-1">
              <p className="truncate text-[13px] font-semibold text-[#101828]">
                {user?.fullName || user?.username}
              </p>
              <p className="truncate text-[11px] text-[#667085]">
                {user ? getRoleDisplayVi(user.role) : ''}
              </p>
            </div>
          </div>
          <button
            type="button"
            onClick={handleLogout}
            className="flex h-9 w-full items-center gap-2.5 rounded-[8px] px-2.5 text-[13px] font-medium text-[#475467] transition hover:bg-[#fef3f2] hover:text-[#b42318]"
          >
            <LogOut className="size-[18px]" />
            <span>Đăng xuất</span>
          </button>
        </div>
      </aside>

      {/* Main area */}
      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-20 flex h-[72px] items-center justify-between border-b border-[#e5e7eb] bg-white px-6">
          <div className="min-w-0">
            <p className="text-[12px] font-medium text-[#667085]">StockHub Operations</p>
            <p className="truncate text-[14px] font-semibold text-[#101828]">
              Xin chào, {user?.fullName || user?.username}
            </p>
          </div>
          <div className="flex items-center gap-3">
            {user && <RoleBadge role={user.role} />}
          </div>
        </header>

        <main className="mx-auto w-full max-w-[1360px] flex-1 p-6">
          <Outlet />
        </main>
      </div>
    </div>
  )
}
