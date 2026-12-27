export type RoomType =
  | 'Entrance' | 'Hall' | 'Stairs' | 'Living' | 'Studio' | 'Kitchen' | 'Lounge'
  | 'MasterBedroom' | 'Bedroom' | 'ChildrenRoom' | 'GuestRoom'
  | 'Bathroom' | 'Ensuite' | 'Wardrobe' | 'Laundry' | 'Pantry' | 'Boiler'
  | 'Office' | 'Library' | 'Gym' | 'Sauna' | 'Cinema' | 'GameRoom' | 'PrayerRoom' | 'WinterGarden' | 'Workshop'
  | 'Garage' | 'Terrace' | 'Balcony' | 'Pool' | 'Parking'

export interface Rect { x: number; z: number; width: number; depth: number; right: number; bottom: number }
export interface Room { id: string; name: string; type: RoomType; bounds: Rect; area: number; isOutdoor: boolean; isWet: boolean }
export type OpeningKind = 'Passage' | 'Door' | 'EntranceDoor' | 'GlassDoor' | 'GarageGate' | 'Window'
export interface Opening { kind: OpeningKind; offset: number; width: number; sill: number; height: number }
export interface Wall {
  x1: number; z1: number; x2: number; z2: number
  roomA: string | null; roomB: string | null
  openings: Opening[]; isVertical: boolean; isExterior: boolean; length: number
}
export interface Level { index: number; name: string; elevation: number; rooms: Room[]; walls: Wall[] }
export interface Staircase { bounds: Rect; landingDepth: number; bottomLevel: number; topLevel: number }
export interface Building {
  width: number; depth: number; levelHeight: number; levels: Level[]
  staircase: Staircase | null; roof: 'Flat' | 'Gable' | 'Hip'; livingArea: number
}
export interface SiteItem { type: 'Pool' | 'Gazebo' | 'Barbecue' | 'Garden' | 'Playground' | 'Jacuzzi' | 'Fountain' | 'SportsCourt' | 'Parking' | 'Sauna' | 'CarLift'; name: string; bounds: Rect }
export interface Site { sotkas: number; plot: Rect; hasFence: boolean; items: SiteItem[] }
export interface Palette {
  facade: string; facadeAccent: string; roof: string; frame: string; wall: string; accentWall: string
  floor: string; tile: string; furniture: string; fabric: string; accent: string; metal: string
}
export interface Design { style: string; name: string; description: string; facadeTexture: 'plaster' | 'brick' | 'wood'; palette: Palette }
export interface EstimateLine { key: string; name: string; unit: string; quantity: number; priceUsd: number; totalUsd: number }
export interface Currency { code: string; symbol: string; perUsd: number }
export interface Estimate {
  sections: { name: string; materialsUsd: number; laborUsd: number; lines: EstimateLine[] }[]
  materialsUsd: number; laborUsd: number; totalUsd: number
  roomCostsUsd: Record<string, number>; currencies: Currency[]
}
export interface Project {
  id: string; title: string; utterances: string[]
  brief: { kind: 'House' | 'Apartment'; apartmentFloor: number | null; features: string[]; wallMaterial: string; placements: { type: RoomType; level: number; count: number | null }[] }
  building: Building; site: Site | null; design: Design; estimate: Estimate; notes: string[]
}
export interface ProjectResult { project: Project; narration: string; canEdit: boolean }
export interface ProjectSummary { id: string; title: string; updatedAt: string }
export interface Account { id: string; name: string; email: string; isAdmin: boolean }
export interface AccountState { user: Account | null; isFirst: boolean }
export interface AdminOverview {
  projectsThisWeek: number
  users: { id: string; name: string; email: string; role: 'User' | 'Admin'; isBlocked: boolean; createdAt: string; projects: number }[]
  projects: { id: string; title: string; updatedAt: string; owner: string | null }[]
}
