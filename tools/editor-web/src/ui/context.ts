import { createContext } from "preact";
import { useContext } from "preact/hooks";
import { Catalog, Json, JsonObject, Kind, NodeDesc, ParamType } from "../model/catalog";
import { Path } from "../model/edit";
import { DisplayContext } from "../model/summary";
import { Problem } from "../model/validate";

export interface PickRequest {
  kind: Kind;
  /** For Signals: the type of the param they fill. */
  paramType?: ParamType;
  title?: string;
  onPick: (d: NodeDesc) => void;
}

/** What the Event editor needs from around it. Paths are relative to the Event entry ({document, references}). */
export interface EventEnv {
  catalog: Catalog;
  display: DisplayContext;
  /** Problems of the document, with core paths ("instructions/0/seconds"). */
  problems: Problem[];
  references: string[];
  /** Object paths of the scene ("Game/Door"), empty outside a scene. */
  objectPaths: string[];
  /** Variable names to suggest. */
  variables: string[];
  set: (path: Path, value: Json | undefined, key?: string) => void;
  apply: (change: (entry: JsonObject) => JsonObject, key?: string) => void;
  pick: (request: PickRequest) => void;
}

export const EventContext = createContext<EventEnv | null>(null);

export function useEventEnv(): EventEnv {
  const env = useContext(EventContext);
  if (!env) throw new Error("EventContext missing");
  return env;
}
