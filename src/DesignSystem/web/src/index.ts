/*
 * @myclub/design-system — public runtime API.
 * Application-agnostic: components, hooks, stores, icons, theme runtime.
 * Styles: `@myclub/design-system/index.css`. Test helpers (Node only):
 * `@myclub/design-system/testing`.
 *
 * Public symbols are listed explicitly (no barrel re-exports).
 */

export { contrastRatio } from './colorMath';

export {
  useClearMutationsOnOpen,
  type ResettableMutation,
} from './hooks/useClearMutationsOnOpen';
export { useDiscardConfirm } from './hooks/useDiscardConfirm';
export {
  useDismissLayer,
  type UseDismissLayerOptions,
} from './hooks/useDismissLayer';
export { useFocusTrap } from './hooks/useFocusTrap';
export { usePresence, type PresenceState } from './hooks/usePresence';
export { useOpenEdge, useSyncWhen } from './hooks/useRenderSync';

export { clearToasts, getToastsSnapshot, notify } from './stores/toastStore';

export {
  TOOLTIP_DELAY_CLOSE_MS,
  TOOLTIP_DELAY_OPEN_MS,
  TOOLTIP_LONG_PRESS_MS,
  TOOLTIP_MOBILE_DISMISS_MS,
  Tooltip,
  type TooltipActivation,
  type TooltipProps,
  type TooltipSide,
} from './components/Tooltip';

export { Alert, type AlertProps, type AlertTone } from './components/Alert';
export { BackLink, type BackLinkProps } from './components/BackLink';
export {
  Button,
  type ButtonIconDensity,
  type ButtonIconTone,
  type ButtonProps,
  type ButtonSize,
  type ButtonVariant,
} from './components/Button';
export { Chip, type ChipTone } from './components/Chip';
export {
  ChoiceSwatch,
  ChoiceTile,
  ChoiceTileGroup,
  type ChoiceSwatchProps,
  type ChoiceTileGroupProps,
  type ChoiceTileProps,
} from './components/ChoiceTile';
export { ColorPicker, type ColorPickerProps } from './components/ColorPicker';
export {
  ConfirmDialog,
  type ConfirmDialogProps,
} from './components/ConfirmDialog';
export { Dialog, type DialogProps, type DialogSize } from './components/Dialog';
export {
  EmptyState,
  type EmptyStateIconSize,
  type EmptyStateProps,
  type EmptyStateSize,
  type EmptyStateVariant,
} from './components/EmptyState';
export {
  DropDownButton,
  type DropDownButtonItem,
  type DropDownButtonProps,
  type DropDownButtonSize,
  type DropDownButtonVariant,
} from './components/DropDownButton';
export {
  Field,
  type FieldMessageTone,
  type FieldProps,
  type FieldWidth,
} from './components/Field';
export { FormGroup, type FormGroupProps } from './components/FormGroup';
export {
  FormSection,
  type FormSectionProps,
  type FormSectionVariant,
} from './components/FormSection';
export {
  GradientSeparator,
  type GradientSeparatorOrientation,
} from './components/GradientSeparator';
export {
  InputNumber,
  type InputNumberControlsLayout,
  type InputNumberProps,
} from './components/InputNumber';
export {
  configureLinkRenderer,
  type DsLinkRenderer,
} from './components/linkContext';
export { LinkProvider } from './components/LinkProvider';
export { Meter, type MeterProps, type MeterTone } from './components/Meter';
export { PageHead } from './components/PageHead';
export {
  PendingLabel,
  type PendingLabelProps,
} from './components/PendingLabel';
export {
  PanelHead,
  type PanelHeadDensity,
  type PanelHeadDisclosure,
  type PanelHeadMetaVariant,
  type PanelHeadTitleStyle,
} from './components/PanelHead';
export {
  Popover,
  type PopoverAlign,
  type PopoverProps,
  type PopoverSide,
} from './components/Popover';
export {
  RatioMessageGauge,
  type RatioMessageGaugeMessageKind,
  type RatioMessageGaugeRatioTone,
  type RatioMessageGaugeSize,
} from './components/RatioMessageGauge';
export {
  ratioMessageGaugeFillRatio,
  ratioMessageGaugeMeterTone,
} from './components/ratioMessageGaugeMeter';
export { ReorderList, type ReorderListProps } from './components/ReorderList';
export {
  Select,
  type SelectOption,
  type SelectProps,
} from './components/Select';
export {
  SelectableTile,
  type SelectableTileProps,
} from './components/SelectableTile';
export { SelectionBar } from './components/SelectionBar';
export {
  Status,
  type StatusDensity,
  type StatusShape,
  type StatusTone,
  type StatusVariant,
} from './components/Status';
export { statusToneFromBadgeTone } from './components/statusTone';
export { Switch, type SwitchProps } from './components/Switch';
export { SwitchPanel, type SwitchPanelProps } from './components/SwitchPanel';
export { TextInput, type TextInputProps } from './components/TextInput';
export { TextLink } from './components/TextLink';
export { Toaster, type ToasterProps } from './components/Toaster';
export {
  ToggleButtonGroup,
  type ToggleButtonGroupProps,
  type ToggleButtonOption,
} from './components/ToggleButtonGroup';
export { Upload, type UploadProps } from './components/Upload';
export { WaitMark, type WaitSize } from './components/WaitMark';

export {
  AttentionIcon,
  CheckCircleIcon,
  CheckIcon,
  ChevronDownIcon,
  ChevronLeftIcon,
  ChevronRightIcon,
  ChevronUpIcon,
  CloseIcon,
  CopyIcon,
  GripIcon,
  InfoIcon,
  MinusIcon,
  PipetteIcon,
  PlusIcon,
  TrashIcon,
} from './icons/coreIcons';
export {
  Icon,
  LucideIcon,
  type AppIconProps,
  type IconSize,
} from './icons/Icon';
export { ToastToneIcon } from './icons/toastIcons';

export {
  configureThemeStorage,
  getThemePreference,
  getThemeStorageKey,
  initTheme,
  resetThemeState,
  setThemePreference,
  useThemeRoot,
  type ResolvedTheme,
  type ThemePreference,
} from './theme';

export type { DesignSystemLabels } from './labels/types';
export { DEFAULT_DESIGN_SYSTEM_LABELS } from './labels/defaultLabels';
export {
  configureDesignSystemLabels,
  resetDesignSystemLabels,
  useDesignSystemLabels,
} from './labels/context';
export { LabelsProvider } from './labels/LabelsProvider';
