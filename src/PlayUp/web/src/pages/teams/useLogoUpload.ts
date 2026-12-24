import { useEffect, useRef, useState } from 'react';
import { uploadMedia } from '../../api';
import { ApiError } from '../../api/http';
import { resizeLogo } from './resizeLogo';

/** Mirrors the Media size limit, to refuse a file before sending it. */
const MAX_LOGO_BYTES = 2 * 1024 * 1024;

export type LogoUpload = ReturnType<typeof useLogoUpload>;

/**
 * Logo upload owned by the form that saves the logo, so it can block submit
 * while a file is in flight. Turning `active` off cancels the upload and
 * ignores its result.
 */
export function useLogoUpload(
  active: boolean,
  onChange: (logoMediaId: string | null) => void,
) {
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);
  const controllerRef = useRef<AbortController | null>(null);

  useEffect(() => {
    if (!previewUrl) {
      return;
    }
    return () => URL.revokeObjectURL(previewUrl);
  }, [previewUrl]);

  useEffect(() => {
    if (!active) {
      return;
    }
    return () => {
      controllerRef.current?.abort();
      setUploading(false);
      setError(null);
      setPreviewUrl(null);
    };
  }, [active]);

  async function upload(file: File, objectUrl: string) {
    if (file.size > MAX_LOGO_BYTES) {
      URL.revokeObjectURL(objectUrl);
      setError(
        new ApiError(
          400,
          'Media payload too large',
          undefined,
          'Media.PayloadTooLarge',
        ),
      );
      return;
    }
    const controller = new AbortController();
    controllerRef.current = controller;
    setPreviewUrl(objectUrl);
    setUploading(true);
    setError(null);
    try {
      const logo = await resizeLogo(file);
      if (controller.signal.aborted) {
        return;
      }
      const metadata = await uploadMedia(logo, controller.signal);
      if (!controller.signal.aborted) {
        onChange(metadata.id);
      }
    } catch (err) {
      if (!controller.signal.aborted) {
        setError(err);
      }
    } finally {
      if (!controller.signal.aborted) {
        setUploading(false);
        setPreviewUrl(null);
      }
    }
  }

  function clear() {
    setError(null);
    setPreviewUrl(null);
    onChange(null);
  }

  return { uploading, error, previewUrl, upload, clear };
}
