# Frontend

Веб-клиент anime-quiz-trainer: Next.js (App Router), React, TypeScript, MobX, MUI.

## Запуск

Команды выполняются из папки `frontend/`.

```bash
npm ci
npm run dev
```

`npm run dev` поднимает сервер по HTTPS и требует локальных сертификатов mkcert `localhost+2.pem` и `localhost+2-key.pem` в этой папке (в git они не попадают).

Адрес API задаётся переменной `NEXT_PUBLIC_API_URL`; если она не задана, используется `http://localhost:5264`.

## Проверки

```bash
npm run typecheck
npm run lint
npm run build
```

Особенности используемой версии Next.js описаны в [AGENTS.md](AGENTS.md).
