/**
 * Production build that gets packaged with the Host: without the development
 * routes, whatever the shell or a local `.env*` file says.
 */
import { execSync } from 'child_process';
import path from 'path';
import { fileURLToPath } from 'url';

const webRoot = path.join(path.dirname(fileURLToPath(import.meta.url)), '..');

execSync('npm run build', {
  cwd: webRoot,
  stdio: 'inherit',
  env: {
    ...process.env,
    NODE_ENV: 'production',
    VITE_PLAYUP_DEV_ROUTES: 'false',
  },
});
