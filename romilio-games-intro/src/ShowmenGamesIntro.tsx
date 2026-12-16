import React from 'react';
import {AbsoluteFill, Composition, Easing, Img, Interactive, interpolate, staticFile, useCurrentFrame, useVideoConfig} from 'remotion';

const asset = (name: string) => staticFile(`showmen/${name}.png`);
const clamp = {extrapolateLeft: 'clamp', extrapolateRight: 'clamp'} as const;

/** Original raster geometry stays fixed. Only the illumination field changes. */
export const ShowmenGamesIntro: React.FC = () => {
  const frame = useCurrentFrame();
  const {fps} = useVideoConfig();
  const time = frame / fps;
  const travel = interpolate(time, [0.5, 2.5], [1390, -80], {...clamp, easing: Easing.bezier(0.35, 0, 0.3, 1)});
  const reflection = interpolate(time, [0.5, 0.8, 2.2, 2.5], [0, 0.9, 0.72, 0], clamp);

  return <AbsoluteFill style={{backgroundColor: '#000'}}>
    <Interactive.Div name="Stationary original logo artwork" style={{position: 'absolute', inset: 0}}>
      <svg viewBox="0 0 1280 720" width="100%" height="100%" style={{position: 'absolute', inset: 0}}>
        <defs>
          {/* Very broad reflected environment: no hard reveal boundary. */}
          <linearGradient id="showmen-ambient" gradientUnits="userSpaceOnUse" x1={travel - 330} y1="280" x2={travel + 330} y2="365">
            <stop offset="0" stopColor="white" stopOpacity={interpolate(time, [0, .5, 2, 2.5], [0, .002, .002, 1], clamp)}/>
            <stop offset="0.5" stopColor="white" stopOpacity={interpolate(time, [.5, 1, 2.5], [0, .28, 1], clamp)}/>
            <stop offset="1" stopColor="white" stopOpacity={interpolate(time, [.5, 1, 2.5], [0, .82, 1], clamp)}/>
          </linearGradient>
          <radialGradient id="showmen-field" gradientUnits="userSpaceOnUse" cx={travel} cy="380" r="330" gradientTransform={`translate(0 380) scale(1 .7) translate(0 -380)`}>
            <stop offset="0" stopColor="white" stopOpacity="0.92"/>
            <stop offset="0.38" stopColor="white" stopOpacity="0.48"/>
            <stop offset="1" stopColor="white" stopOpacity="0"/>
          </radialGradient>
          <mask id="showmen-light"><rect width="1280" height="720" fill="url(#showmen-ambient)"/><rect width="1280" height="720" fill="url(#showmen-field)" opacity={reflection}/></mask>
          <mask id="showmen-surface"><image href={asset('title-mask')} width="1280" height="720"/></mask>
          <mask id="showmen-bevel"><image href={asset('title-specular')} width="1280" height="720"/></mask>
          {/* Two anisotropic reflections strike existing bevels at different angles. */}
          <radialGradient id="showmen-edge" gradientUnits="userSpaceOnUse" cx={travel} cy="350" r="150" gradientTransform="translate(0 350) skewX(-24) scale(1 .44) translate(0 -350)">
            <stop offset="0" stopColor="#e5f2ff"/><stop offset="0.22" stopColor="#c5dcfa" stopOpacity="0.8"/><stop offset="1" stopColor="#bed7f5" stopOpacity="0"/>
          </radialGradient>
          <filter id="showmen-bloom" x="-30%" y="-100%" width="160%" height="300%"><feGaussianBlur stdDeviation="2.2"/></filter>
        </defs>
        <image href={asset('title')} width="1280" height="720" mask="url(#showmen-light)"/>
        <g opacity={reflection}>
          <rect width="1280" height="720" fill="url(#showmen-field)" mask="url(#showmen-surface)" opacity="0.10"/>
          <rect width="1280" height="720" fill="url(#showmen-edge)" mask="url(#showmen-bevel)" opacity="0.85"/>
          <g filter="url(#showmen-bloom)" opacity="0.22"><rect width="1280" height="720" fill="url(#showmen-edge)" mask="url(#showmen-bevel)"/></g>
        </g>
      </svg>
    </Interactive.Div>
    <Interactive.Div name="GAMES metallic fade" style={{position: 'absolute', inset: 0, opacity: interpolate(frame, [2 * fps, 3 * fps], [0, 1], {...clamp, easing: Easing.bezier(.42, 0, .58, 1)})}}>
      <Img src={asset('games')} style={{width: '100%', height: '100%', position: 'absolute', inset: 0}}/>
      <svg viewBox="0 0 1280 720" width="100%" height="100%" style={{position: 'absolute', inset: 0}}>
        <defs>
          <mask id="showmen-games-bevel"><image href={asset('games-specular')} width="1280" height="720"/></mask>
          <radialGradient id="showmen-games-light" gradientUnits="userSpaceOnUse" cx={interpolate(time, [2, 3], [870, 420], clamp)} cy="423" r="115">
            <stop offset="0" stopColor="#d6e9ff" stopOpacity=".6"/><stop offset="1" stopColor="#d6e9ff" stopOpacity="0"/>
          </radialGradient>
        </defs>
        <rect width="1280" height="720" fill="url(#showmen-games-light)" mask="url(#showmen-games-bevel)" opacity={interpolate(time, [2, 2.4, 3], [0, .3, 0], clamp)}/>
      </svg>
    </Interactive.Div>
  </AbsoluteFill>;
};

export const ShowmenGamesIntroComposition = () => <Composition id="ShowmenGamesIntro" component={ShowmenGamesIntro} durationInFrames={150} fps={30} width={1920} height={1080}/>;
