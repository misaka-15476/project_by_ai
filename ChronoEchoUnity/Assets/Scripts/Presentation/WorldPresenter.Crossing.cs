using ChronoEcho.Core;
using UnityEngine;
using System.Collections.Generic;

namespace ChronoEcho.Presentation
{
    public sealed partial class WorldPresenter
    {
        private readonly List<SpriteRenderer> _westBank = new List<SpriteRenderer>();
        private Vector3 _fromCamera, _toCamera, _arrivalFeet;
        private float _walkDuration;
        private bool _keepBank, _reverseWalk;
        private float _edgeX;

        // Align the last floor of the old room with the new entrance in local tile units.
        public void KeepWestBank(LevelData old, LevelData next, Camera camera, bool left, bool upper)
        {
            _reverseWalk=left;
            _edgeX=left ? next.Width+1.1f : -1.1f;
            int from=left ? old.Spawn.Ty : old.Goal.Ty;
            int to=left ? next.Goal.Ty : next.Spawn.Ty;
            var shift = new Vector3(left ? next.Width : -old.Width,next.Height-to-(old.Height-from),0);
            _fromCamera = camera.transform.position + shift;
            int count = 0;
            foreach (var tile in _tileRenderers)
            {
                if (!tile.gameObject.activeSelf || (left ? tile.transform.position.x : old.Width-tile.transform.position.x) > 2*camera.orthographicSize*camera.aspect+1) continue;
                var copy = GetOrAddRenderer(_westBank,count++,"PreviousRoad",_tilesRoot,"Tiles",1);
                copy.gameObject.SetActive(true);
                copy.sprite = tile.sprite;
                copy.color = tile.color;
                copy.transform.position = tile.transform.position + shift;
                copy.transform.localScale = tile.transform.localScale;
            }
            HideTail(_westBank,count);
            _keepBank = true;
        }

        public bool StartWalk(WorldView view, Camera cam)
        {
            _toCamera = cam.transform.position;
            var level = view.Level;
            var player=view.Player;
            _arrivalFeet = new Vector3((player.X+player.W/2)/32,level.Height-(player.Y+player.H)/32,0);
            _walkDuration = Mathf.Max(.3f,Mathf.Abs(_arrivalFeet.x-_edgeX)/8f);
            _playerSlashRenderer.gameObject.SetActive(false);
            _playerScarfLine.gameObject.SetActive(false);
            return WalkAcross(cam,0);
        }

        public bool WalkAcross(Camera cam, float elapsed)
        {
            float t = Mathf.Clamp01(elapsed/_walkDuration);
            cam.transform.position = Vector3.Lerp(_fromCamera,_toCamera,Mathf.SmoothStep(0,1,t));
            _playerMotion.Advance(PlayerAnimState.Run,Time.unscaledDeltaTime);
            _playerRenderer.sprite = Animations.Hero(_playerMotion,false);
            _playerRenderer.transform.localScale = new Vector3(_reverseWalk ? -1 : 1,1,1);
            var feet = _arrivalFeet;
            feet.x = Mathf.Lerp(_edgeX,feet.x,t);
            _playerRenderer.transform.position = feet + Vector3.up * (_playerRenderer.sprite.bounds.extents.y - _playerRenderer.sprite.bounds.center.y);
            if (t < 1) return true;
            HideTail(_westBank,0);
            return false;
        }
    }
}
