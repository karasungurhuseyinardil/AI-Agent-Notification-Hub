import React, { useState } from 'react';
import { Eye, EyeOff, Lock } from 'lucide-react';
import { cn } from '@/lib/utils';

interface PasswordInputProps {
  value: string;
  onChange: (value: string) => void;
  id?: string;
  placeholder?: string;
  /** Tarayıcının parola yöneticisine ne olduğunu söyler: `current-password` ya da `new-password`. */
  autoComplete?: string;
  minLength?: number;
  required?: boolean;
  autoFocus?: boolean;
  /** Solda kilit ikonu göster. Giriş ve sıfırlama ekranlarının düzeni bunu kullanıyor. */
  leadingIcon?: boolean;
  /** Ek sınıflar; yazı boyutu gibi ekrandan ekrana değişen ayarlar buradan geçer. */
  className?: string;
}

/**
 * Göster/gizle düğmesi olan parola alanı.
 *
 * Tek bir bileşende toplanıyor çünkü panelde altı ayrı parola alanı var; her birine
 * elle düğme eklemek, birinin unutulması ya da farklı davranması demekti.
 */
export const PasswordInput: React.FC<PasswordInputProps> = ({
  value,
  onChange,
  id,
  placeholder,
  autoComplete,
  minLength,
  required,
  autoFocus,
  leadingIcon = false,
  className,
}) => {
  const [isVisible, setIsVisible] = useState(false);

  return (
    <div className="relative">
      {leadingIcon && (
        <Lock className="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-500 pointer-events-none" />
      )}

      <input
        id={id}
        type={isVisible ? 'text' : 'password'}
        value={value}
        onChange={(event) => onChange(event.target.value)}
        placeholder={placeholder}
        autoComplete={autoComplete}
        minLength={minLength}
        required={required}
        autoFocus={autoFocus}
        className={cn(
          'w-full py-2.5 rounded-xl bg-slate-900/80 border border-slate-700 text-white',
          'placeholder-slate-500 focus:outline-none focus:border-blue-500 focus:ring-1 focus:ring-blue-500',
          leadingIcon ? 'pl-9' : 'pl-3.5',

          // Sağ dolgu düğmeye yer açıyor; olmasaydı uzun parolalar ikonun altına girerdi.
          'pr-10',
          className,
        )}
      />

      <button
        type="button"
        onClick={() => setIsVisible((current) => !current)}
        // Sekme sırasının dışında: klavyeyle ilerleyen kullanıcı parolayı yazıp doğrudan
        // gönder düğmesine geçsin, araya görsel bir açma anahtarı girmesin.
        tabIndex={-1}
        aria-label={isVisible ? 'Parolayı gizle' : 'Parolayı göster'}
        aria-pressed={isVisible}
        title={isVisible ? 'Parolayı gizle' : 'Parolayı göster'}
        className="absolute right-2 top-1/2 -translate-y-1/2 p-1.5 rounded-lg text-slate-500 hover:text-slate-200 hover:bg-slate-800/60 transition-colors"
      >
        {isVisible ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
      </button>
    </div>
  );
};
