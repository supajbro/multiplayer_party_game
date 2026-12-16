import { RomilioGamesIntroComposition } from "./RomilioGamesIntro";
import { GTA6RecordCompositions } from "./GTA6RecordShort";
import { LeonidaCompositions } from "./Leonida/Short";
import { ShowmenGamesIntroComposition } from "./ShowmenGamesIntro";

export const RemotionRoot: React.FC = () => {
  return (
    <>
      <ShowmenGamesIntroComposition />
      <RomilioGamesIntroComposition />
      <GTA6RecordCompositions />
      <LeonidaCompositions />
    </>
  );
};
