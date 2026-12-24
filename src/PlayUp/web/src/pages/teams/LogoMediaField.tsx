import { useTranslation } from 'react-i18next';
import { Alert, Field } from '@myclub/design-system';
import { Upload } from '@myclub/design-system';
import { mediaContentUrl } from '../../playup-ui/mediaContentUrl';
import { MutationError } from '../../ui';
import { UnreadableImageError } from './resizeLogo';
import type { LogoUpload } from './useLogoUpload';

type LogoMediaFieldProps = {
  value: string | null;
  upload: LogoUpload;
  disabled?: boolean;
  label: string;
};

/**
 * Feature adapter: DS Upload + Media API.
 * Lives under pages/ — not design-system (API + i18n feature).
 */
export function LogoMediaField({
  value,
  upload,
  disabled = false,
  label,
}: LogoMediaFieldProps) {
  const { t } = useTranslation('structure');
  const previewUrl =
    upload.previewUrl ?? (value ? mediaContentUrl(value) : null);

  return (
    <Field label={label}>
      <Upload
        value={previewUrl}
        uploading={upload.uploading}
        disabled={disabled}
        emptyLabel={t('logo.add')}
        removeLabel={t('logo.clear')}
        onChange={(nextUrl, file) => {
          if (file && nextUrl) {
            void upload.upload(file, nextUrl);
          } else {
            upload.clear();
          }
        }}
      />
      {upload.error instanceof UnreadableImageError ? (
        <Alert tone="danger" role="alert">
          <span>{t('logo.unreadable')}</span>
        </Alert>
      ) : upload.error ? (
        <MutationError error={upload.error} />
      ) : null}
    </Field>
  );
}
