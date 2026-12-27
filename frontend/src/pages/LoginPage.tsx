import { useState, type FormEvent } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import { Box, Eye, EyeOff, Loader2, Lock, LogIn, Shield, UserPlus } from 'lucide-react'
import { useAuth } from '../context/AuthContext'
import { ApiError } from '../lib/api'
import { Alert } from '../components/ui'

export function LoginPage() {
  const { login, register } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const from = (location.state as { from?: { pathname?: string; search?: string } } | null)?.from

  const [mode, setMode] = useState<'login' | 'register'>('login')
  const [usernameOrEmail, setUsernameOrEmail] = useState('')
  const [fullName, setFullName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<{ title: string; message: string } | null>(null)

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault()
    setError(null)

    setSubmitting(true)
    try {
      if (mode === 'login') {
        if (!usernameOrEmail.trim() || !password) {
          setError({
            title: 'Thiếu thông tin',
            message: 'Vui lòng nhập đầy đủ tên đăng nhập/email và mật khẩu.',
          })
          setSubmitting(false)
          return
        }
        await login(usernameOrEmail.trim(), password)
      } else {
        if (!usernameOrEmail.trim() || !fullName.trim() || !email.trim() || password.length < 8) {
          setError({
            title: 'Thông tin chưa hợp lệ',
            message: 'Vui lòng điền đầy đủ thông tin (mật khẩu tối thiểu 8 ký tự).',
          })
          setSubmitting(false)
          return
        }
        await register({
          username: usernameOrEmail.trim(),
          fullName: fullName.trim(),
          email: email.trim(),
          password,
        })
      }

      const redirectTo = from?.pathname ? `${from.pathname}${from.search ?? ''}` : '/inventory'
      navigate(redirectTo, { replace: true })
    } catch (err) {
      if (err instanceof ApiError) {
        if (err.status === 429) {
          setError({
            title: 'Thử lại sau ít phút',
            message: 'Bạn đã thao tác quá nhiều lần. Vui lòng đợi ít phút rồi thử lại.',
          })
        } else if (err.status === 401) {
          setError({
            title: 'Đăng nhập thất bại',
            message: 'Tên đăng nhập hoặc mật khẩu không chính xác.',
          })
        } else {
          setError({
            title: mode === 'login' ? 'Không thể đăng nhập' : 'Không thể đăng ký',
            message: err.detail,
          })
        }
      } else {
        setError({
          title: 'Lỗi kết nối',
          message: 'Không thể kết nối tới máy chủ. Vui lòng thử lại.',
        })
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="bg-grid-subtle flex min-h-screen flex-col bg-[#f4f5f7]">
      {/* Brand Header */}
      <header className="flex h-[76px] items-center justify-between border-b border-[#e5e7eb] bg-white px-6 md:px-10">
        <div className="flex items-center gap-2.5">
          <div className="flex size-9 items-center justify-center rounded-[8px] bg-[#1e40af] text-white">
            <Box className="size-5" />
          </div>
          <span className="text-[21px] font-bold tracking-tight text-[#101828]">StockHub</span>
        </div>
        <div className="inline-flex h-7 items-center gap-1.5 rounded-[6px] bg-[#f4f5f7] px-2.5 text-[12px] font-medium text-[#475467]">
          <Shield className="size-3.5" />
          <span>Hệ thống nội bộ</span>
        </div>
      </header>

      {/* Main Card */}
      <main className="flex flex-1 flex-col items-center justify-center p-4">
        <div className="w-full max-w-[440px] rounded-[16px] border border-[#e5e7eb] bg-white p-8 shadow-[0_6px_20px_rgba(15,23,41,0.06)]">
          <div className="mb-6">
            <div className="mb-3 flex size-11 items-center justify-center rounded-[10px] bg-[#eef2ff] text-[#1e40af]">
              {mode === 'login' ? <Lock className="size-5" /> : <UserPlus className="size-5" />}
            </div>
            <h1 className="text-[28px] leading-9 font-bold tracking-tight text-[#101828]">
              {mode === 'login' ? 'Đăng nhập' : 'Đăng ký tài khoản'}
            </h1>
            <p className="mt-1 text-[14px] text-[#475467]">
              {mode === 'login'
                ? 'Sử dụng tài khoản được cấp để vào StockHub.'
                : 'Tạo tài khoản nhân viên kho mới để bắt đầu sử dụng.'}
            </p>
          </div>

          {error && (
            <div className="mb-4">
              <Alert
                variant="error"
                title={error.title}
                message={error.message}
                onClose={() => setError(null)}
              />
            </div>
          )}

          <form onSubmit={handleSubmit} className="space-y-4">
            <div>
              <label
                htmlFor="username"
                className="mb-1.5 flex items-center gap-1 text-[13px] font-semibold text-[#101828]"
              >
                <span>{mode === 'login' ? 'Tên đăng nhập hoặc email' : 'Tên đăng nhập'}</span>
                <span className="text-[#1e40af]">*</span>
              </label>
              <input
                id="username"
                type="text"
                autoComplete="username"
                value={usernameOrEmail}
                onChange={(e) => setUsernameOrEmail(e.target.value)}
                placeholder={mode === 'login' ? 'Nhập tên đăng nhập hoặc email' : 'Ví dụ: nguyenvana'}
                disabled={submitting}
                className="h-11 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[14px] text-[#101828] placeholder:text-[#667085] focus:border-[#1e40af] focus:ring-2 focus:ring-[#1e40af]/15 focus:outline-none disabled:bg-[#f9fafb]"
              />
            </div>

            {mode === 'register' && (
              <>
                <div>
                  <label
                    htmlFor="fullName"
                    className="mb-1.5 flex items-center gap-1 text-[13px] font-semibold text-[#101828]"
                  >
                    <span>Họ và tên</span>
                    <span className="text-[#1e40af]">*</span>
                  </label>
                  <input
                    id="fullName"
                    type="text"
                    value={fullName}
                    onChange={(e) => setFullName(e.target.value)}
                    placeholder="Nhập họ và tên"
                    disabled={submitting}
                    className="h-11 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[14px] text-[#101828] placeholder:text-[#667085] focus:border-[#1e40af] focus:ring-2 focus:ring-[#1e40af]/15 focus:outline-none disabled:bg-[#f9fafb]"
                  />
                </div>
                <div>
                  <label
                    htmlFor="email"
                    className="mb-1.5 flex items-center gap-1 text-[13px] font-semibold text-[#101828]"
                  >
                    <span>Email</span>
                    <span className="text-[#1e40af]">*</span>
                  </label>
                  <input
                    id="email"
                    type="email"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder="email@stockhub.local"
                    disabled={submitting}
                    className="h-11 w-full rounded-[8px] border border-[#e5e7eb] bg-white px-3 text-[14px] text-[#101828] placeholder:text-[#667085] focus:border-[#1e40af] focus:ring-2 focus:ring-[#1e40af]/15 focus:outline-none disabled:bg-[#f9fafb]"
                  />
                </div>
              </>
            )}

            <div>
              <label
                htmlFor="password"
                className="mb-1.5 flex items-center gap-1 text-[13px] font-semibold text-[#101828]"
              >
                <span>Mật khẩu</span>
                <span className="text-[#1e40af]">*</span>
              </label>
              <div className="relative">
                <input
                  id="password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder={mode === 'login' ? 'Nhập mật khẩu' : 'Tối thiểu 8 ký tự'}
                  disabled={submitting}
                  className="h-11 w-full rounded-[8px] border border-[#e5e7eb] bg-white pr-10 pl-3 text-[14px] text-[#101828] placeholder:text-[#667085] focus:border-[#1e40af] focus:ring-2 focus:ring-[#1e40af]/15 focus:outline-none disabled:bg-[#f9fafb]"
                />
                <button
                  type="button"
                  onClick={() => setShowPassword((prev) => !prev)}
                  className="absolute top-1/2 right-3 -translate-y-1/2 text-[#667085] hover:text-[#101828]"
                  aria-label={showPassword ? 'Ẩn mật khẩu' : 'Hiện mật khẩu'}
                >
                  {showPassword ? <EyeOff className="size-[18px]" /> : <Eye className="size-[18px]" />}
                </button>
              </div>
            </div>

            <button
              type="submit"
              disabled={submitting}
              className="mt-2 inline-flex h-11 w-full items-center justify-center gap-2 rounded-[8px] bg-[#1e40af] px-4 text-[14px] font-semibold text-white transition hover:bg-[#1d4ed8] disabled:cursor-not-allowed disabled:opacity-70"
            >
              {submitting ? (
                <>
                  <Loader2 className="size-[18px] animate-spin" />
                  <span>Đang xử lý...</span>
                </>
              ) : mode === 'login' ? (
                <>
                  <LogIn className="size-[18px]" />
                  <span>Đăng nhập</span>
                </>
              ) : (
                <>
                  <UserPlus className="size-[18px]" />
                  <span>Đăng ký</span>
                </>
              )}
            </button>
          </form>
        </div>

        <p className="mt-5 text-[13px] text-[#475467]">
          {mode === 'login' ? (
            <>
              Chưa có tài khoản?{' '}
              <button
                type="button"
                onClick={() => {
                  setMode('register')
                  setError(null)
                }}
                className="font-semibold text-[#1e40af] hover:underline"
              >
                Đăng ký ngay
              </button>
            </>
          ) : (
            <>
              Đã có tài khoản?{' '}
              <button
                type="button"
                onClick={() => {
                  setMode('login')
                  setError(null)
                }}
                className="font-semibold text-[#1e40af] hover:underline"
              >
                Quay lại đăng nhập
              </button>
            </>
          )}
        </p>
      </main>

      {/* Footer */}
      <footer className="flex h-16 items-center justify-between border-t border-[#e5e7eb] bg-white px-6 text-[12px] text-[#475467] md:px-10">
        <span className="font-semibold">StockHub / Vận hành kho</span>
        <span className="font-medium">Tiếng Việt (VI)</span>
      </footer>
    </div>
  )
}
