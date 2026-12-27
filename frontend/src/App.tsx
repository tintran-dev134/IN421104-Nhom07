import type { ReactNode } from 'react'
import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { AuthProvider, useAuth } from './context/AuthContext'
import { AppLayout } from './components/Layout'
import { LoginPage } from './pages/LoginPage'
import { InventoryPage } from './pages/InventoryPage'
import { VouchersPage } from './pages/VouchersPage'
import { ReportsPage } from './pages/ReportsPage'
import { WarehousesPage } from './pages/WarehousesPage'
import { ProductsPage } from './pages/ProductsPage'
import { UsersPage } from './pages/UsersPage'
import { ApprovalPage } from './pages/ApprovalPage'
import { UserRole, type UserRoleValue } from './types/api'

function RequireAuth({
  children,
  roles,
}: {
  children: ReactNode
  roles?: UserRoleValue[]
}) {
  const { isAuthenticated, hasRole } = useAuth()
  const location = useLocation()

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: location }} replace />
  }

  if (roles && !hasRole(...roles)) {
    return <Navigate to="/inventory" replace />
  }

  return <>{children}</>
}

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />

          <Route
            path="/"
            element={
              <RequireAuth>
                <AppLayout />
              </RequireAuth>
            }
          >
            <Route index element={<Navigate to="/inventory" replace />} />
            <Route path="inventory" element={<InventoryPage />} />
            <Route path="vouchers" element={<VouchersPage />} />
            <Route
              path="reports"
              element={
                <RequireAuth roles={[UserRole.Manager, UserRole.Accountant]}>
                  <ReportsPage />
                </RequireAuth>
              }
            />
            <Route
              path="approval"
              element={
                <RequireAuth roles={[UserRole.Manager, UserRole.Accountant]}>
                  <ApprovalPage />
                </RequireAuth>
              }
            />
            <Route
              path="warehouses"
              element={
                <RequireAuth roles={[UserRole.Manager]}>
                  <WarehousesPage />
                </RequireAuth>
              }
            />
            <Route
              path="products"
              element={
                <RequireAuth roles={[UserRole.Manager]}>
                  <ProductsPage />
                </RequireAuth>
              }
            />
            <Route
              path="users"
              element={
                <RequireAuth roles={[UserRole.Manager]}>
                  <UsersPage />
                </RequireAuth>
              }
            />
          </Route>

          <Route path="*" element={<Navigate to="/inventory" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  )
}
