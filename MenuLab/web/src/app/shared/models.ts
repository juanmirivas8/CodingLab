export type TaxDisplayMode = 'TaxInclusive' | 'TaxExclusive';
export type LocationType = 'Restaurant' | 'Bar' | 'Cafe' | 'FoodTruck' | 'Kiosk' | 'Other';
export const LOCATION_TYPES: readonly LocationType[] = ['Restaurant', 'Bar', 'Cafe', 'FoodTruck', 'Kiosk', 'Other'];

export interface LocaleSettings {
  defaultLanguage: string;
  supportedLanguages: string[];
  currency: string;
  timeZone: string;
  taxDisplayMode: TaxDisplayMode;
}

export interface RoleAssignment { id: string; role: string; scopeType: string; scopeId: string | null }

export interface StaffOrganization {
  id: string;
  name: string;
  isSuspended: boolean;
  isOwnerVerified: boolean;
  roles: RoleAssignment[];
}

export interface StaffMe {
  id: string;
  email: string;
  emailConfirmed: boolean;
  twoFactorEnabled: boolean;
  isPlatformAdmin: boolean;
  organizations: StaffOrganization[];
}

export interface Providers { staff: string[]; guest: string[] }

export interface Brand { id: string; name: string; isActive: boolean; localeDefaults: LocaleSettings }

export interface Location {
  id: string; brandId: string; name: string; type: LocationType; slug: string; isActive: boolean; locale: LocaleSettings; guestPath: string;
}

export interface Table { id: string; locationId: string; label: string; guestPath: string }

export type CapabilityValue = 'On' | 'Off';
export type SettingLevel = 'Platform' | 'Organization' | 'Brand' | 'Location';

export interface Capability {
  key: string;
  description: string;
  kind: string;
  platformDefault: CapabilityValue;
  setting: CapabilityValue | null;
  isLocked: boolean;
  effective: CapabilityValue;
  source: SettingLevel;
  sourceName: string | null;
  lockedBy: SettingLevel | null;
  lockedByName: string | null;
  isSettingOverridden: boolean;
  isLockedAbove: boolean;
}

export interface CapabilityPage { level: SettingLevel; canEdit: boolean; canLock: boolean; capabilities: Capability[] }
