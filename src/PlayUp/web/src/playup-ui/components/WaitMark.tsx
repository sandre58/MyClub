import type { ReactNode } from 'react';
import {
  WaitMark as DesignSystemWaitMark,
  type WaitSize,
} from '../../design-system/components/WaitMark';
import { PlayUpLockupMark } from '../PlayUpLockupMark';

export type { WaitSize };

/** Play'Up wait: the design-system WaitMark with the Play'Up lockup mark. */
export function WaitMark({
  children,
  size,
}: {
  children: ReactNode;
  size?: WaitSize;
}) {
  return (
    <DesignSystemWaitMark
      size={size}
      mark={<PlayUpLockupMark className="ds-wait__mark" />}
    >
      {children}
    </DesignSystemWaitMark>
  );
}
