from typing import Any, Callable, Generic, Literal, Protocol, TypeVar, overload

_Handler = TypeVar('_Handler', bound=Callable[..., Any])
_T = TypeVar('_T')
_Owner = TypeVar('_Owner')
_SharedScope = Literal['map', 'Map', 'round', 'Round', 'local', 'Local', 'event', 'Event']

class _Decorator(Protocol):
    def __call__(self, handler: _Handler) -> _Handler:
        """Registers a function as an event handler.

        :param handler: Event handler.
        :returns: The supplied function.
        """
        ...

class _OwnedVariable(Generic[_Owner, _T]):
    def __getitem__(self, owner: _Owner) -> _T:
        """Reads an owner's game variable.

        :param owner: Player or entity.
        :returns: The owner's current variable value.
        """
        ...
    def __setitem__(self, owner: _Owner, value: _T) -> None:
        """Writes an owner's game variable.

        :param owner: Player or entity.
        :param value: New value.
        """
        ...

class VariableDeclaration:
    initial: object
    scope: str
    value_type: str | None
    def initializer(self) -> Any:
        """Prepares a variable's initial value for export to the map.

        :returns: Initial value in the compiler's format.
        """
        ...

class EntityTemplate:
    prefab: str
    kind: str
    team: str

class _RaycastHit:
    hit: bool
    entity: EntityRef
    point: Vector2
    normal: Vector2
    distance: float
    def __getitem__(self, key: str) -> Any:
        """Reads a field from the raycast result.

        :param key: Field name. Use hit, entity, point, normal, or distance.
        :returns: Field value.
        """
        ...

class PlayerRef:
    def activate(self, *, on_error: Callable[[], None] = ...) -> None:
        """Activates the game object.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def add_score(self, score: int, /, *, on_error: Callable[[], None] = ...) -> None:
        """Adds the specified amount to the target's score.

        :param score: Number of points.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``AddScore``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def add_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Adds a tag to the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``AddTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def apply_force(self, force: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies force to a physics body.

        :param force: Force vector to apply.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyForce``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def apply_impulse(self, impulse: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies an impulse to the player's body.

        :param impulse: Impulse vector to apply to the body.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ApplyImpulse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def apply_torque(self, torque: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies torque to a physics body.

        :param torque: Amount of torque.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyTorque``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def attach(self, anchor: PlayerRef | NpcRef | EntityRef | None, /, *, on_error: Callable[[], None] = ...) -> None:
        """Attaches a physics body to the specified target.

        :param anchor: Reference to the other body. None attaches this body to the world.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Attach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def change_species(self, species: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the player's character species.

        :param species: Name of the new character species.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ChangeSpecies``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def change_team(self, team: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Moves the player to another team.

        :param team: Team name.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ChangeTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def clear_inventory(self, *, on_error: Callable[[], None] = ...) -> None:
        """Clears the player's inventory.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ClearInventory``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def damage(self, amount: float, details: PlayerRef | str | dict[str, Any] | None = ..., /, *, on_error: Callable[[], None] = ...) -> None:
        """Deals damage to the specified player.

        :param amount: Amount of damage to deal.
        :param details: Optional information about the source of damage or death.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def damage_body_part(self, body_part: int | str, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Deals damage to the specified body part.

        :param body_part: Body part name or numeric ID.
        :param amount: Amount of damage to deal.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``DamageBodyPart``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def deactivate(self, *, on_error: Callable[[], None] = ...) -> None:
        """Deactivates the game object.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Deactivate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def detach(self, *, on_error: Callable[[], None] = ...) -> None:
        """Detaches the physics body.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Detach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def equip_weapon(self, weapon: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Equips the specified weapon for the player.

        :param weapon: Name of the weapon to equip.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``EquipWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def exit_vehicle(self, *, on_error: Callable[[], None] = ...) -> None:
        """Makes the player leave their vehicle.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ExitVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def follow_with_camera(self, entity: EntityRef, /, *, on_error: Callable[[], None] = ...) -> None:
        """Makes the recipient's camera follow an object.

        :param entity: Reference to the object the camera should follow.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``FollowEntity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def force_release(self, *, on_error: Callable[[], None] = ...) -> None:
        """Makes the player release the object or character they are holding.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ForceRelease``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def give_item(self, item: str, count: int, /, *, on_error: Callable[[], None] = ...) -> None:
        """Gives the player the specified quantity of items.

        :param item: Name of the item to give.
        :param count: Item quantity.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``GiveItem``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def give_weapon(self, weapon: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Gives the specified weapon to the player.

        :param weapon: Name of the weapon to give.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``GiveWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def heal(self, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Restores the player's health.

        :param amount: Amount of health to restore.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def kill(self, details: PlayerRef | str | dict[str, Any] | None = ..., /, *, on_error: Callable[[], None] = ...) -> None:
        """Kills the specified player's character.

        :param details: Optional information about the source of damage or death.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Kill``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def remove_item(self, item: str, count: int, /, *, on_error: Callable[[], None] = ...) -> None:
        """Removes the specified quantity of items from the player.

        :param item: Name of the item to remove.
        :param count: Item quantity.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``RemoveItem``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def remove_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Removes a tag from the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``RemoveTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def remove_weapon(self, weapon: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Removes the specified weapon from the player's inventory.

        :param weapon: Name of the weapon to remove.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``RemoveWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def reset_camera(self, *, on_error: Callable[[], None] = ...) -> None:
        """Returns the game camera to its normal controls.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``Reset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def respawn(self, position: Vector2 | None = ..., /, *, on_error: Callable[[], None] = ...) -> None:
        """Respawns the player at the specified or default position.

        :param position: Respawn position. None uses the game's default. Available in multiplayer.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Respawn``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def restore_body(self, *, on_error: Callable[[], None] = ...) -> None:
        """Restores the player's character body.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``RestoreBody``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_ammo(self, weapon: str, count: int, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the ammunition count for the specified weapon.

        :param weapon: Weapon name.
        :param count: Amount of ammunition.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetAmmo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_angular_velocity(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the angular velocity.

        :param value: New value for the AngularVelocity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_bounciness(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the bounce coefficient.

        :param value: New value for the Bounciness property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_camera_position(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Moves the recipient's camera to a world position.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SetPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def set_camera_zoom(self, zoom: Any, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the recipient's camera zoom.

        :param zoom: Camera zoom factor.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SetZoom``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def set_collision_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether collisions are enabled for the object.

        :param value: New value for the CollisionEnabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_color(self, value: Color, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's color.

        :param value: New value for the Color property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_consciousness(self, conscious: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the character's conscious state.

        :param conscious: True restores consciousness. False makes the character unconscious.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetConsciousness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_damage_multiplier(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the outgoing damage multiplier.

        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier / DamageMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_damage_received_multiplier(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the incoming damage multiplier.

        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier / DamageReceivedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether the object is enabled.

        :param value: New value for the Enabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_friction(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the friction coefficient.

        :param value: New value for the Friction property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_gravity_multiplier(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the player's gravity multiplier.

        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier / GravityMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_gravity_scale(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the gravity scale of the physics body.

        :param value: New value for the GravityScale property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_health(self, health: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the player's health.

        :param health: New health value.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetHealth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_input_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether player input is enabled.

        :param value: True enables player input. False disables it.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier / InputEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_invulnerable(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether the player is invulnerable.

        :param value: True grants invulnerability. False removes it.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier / Invulnerable``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_jump_multiplier(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the jump multiplier.

        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier / JumpMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_lives(self, lives: int, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the player's remaining lives.

        :param lives: Number of remaining lives. Available in multiplayer.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetLives``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_loadout(self, loadout: list[Any], /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the player's loadout from an array.

        :param loadout: Loadout for the player.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetLoadout``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_mass(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the mass of the physics body.

        :param value: New value for the Mass property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_modifier(self, modifier: str, value: float | bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes a specific gameplay modifier for the player.

        :param modifier: Player modifier name, for example SpeedMultiplier.
        :param value: New modifier value.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_observer(self, observer: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the player's observer mode.

        :param observer: True enables observer mode. False disables it.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetObserver``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_opacity(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's opacity.

        :param value: New value for the Opacity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_physics_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether physics simulation is enabled for the body.

        :param value: New value for the PhysicsEnabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_position(self, value: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the position in world coordinates.

        :param value: New value for the Position property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_rotation(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the rotation angle.

        :param value: New value for the Rotation property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_scale(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's scale.

        :param value: New value for the Scale property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_score(self, score: int, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the target's score.

        :param score: Number of points.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``SetScore``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def set_speed_multiplier(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the movement speed multiplier.

        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier / SpeedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def set_velocity(self, value: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the linear velocity.

        :param value: New value for the Velocity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_visible(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's visibility.

        :param value: New value for the Visible property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def shake_camera(self, strength: Any, duration: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Shakes the camera for the specified duration.

        :param strength: Camera shake strength.
        :param duration: Duration in seconds.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``Shake``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def smooth_camera_position(self, position: Vector2, /, *, duration: Any = ..., curve: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Moves the recipient's camera smoothly to the specified position.

        :param position: Point in world coordinates.
        :param duration: Duration in seconds.
        :param curve: Easing curve for a smooth camera transition.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SmoothPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def smooth_camera_zoom(self, zoom: Any, /, *, duration: Any = ..., curve: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Changes the recipient's camera zoom smoothly.

        :param zoom: Camera zoom factor.
        :param duration: Duration in seconds.
        :param curve: Easing curve for a smooth camera transition.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SmoothZoom``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def smooth_reset_camera(self, *, duration: Any = ..., curve: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Returns the camera smoothly to its normal controls.

        :param duration: Duration in seconds.
        :param curve: Easing curve for a smooth camera transition.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SmoothReset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def teleport(self, position: Vector2, reset_velocity: bool = ..., /, *, on_error: Callable[[], None] = ...) -> None:
        """Moves the player to the specified world position.

        :param position: Point in world coordinates.
        :param reset_velocity: If True, reset the player's velocity when teleporting.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Teleport Player, operation ``Teleport``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def watch_collisions(self, enabled: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables collision tracking for the body.

        :param enabled: Whether to track collisions.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``WatchCollisions``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def get_aim_direction(self) -> Vector2:
        """Reads the aim direction.

        :returns: Value of the AimDirection property, of type Vector2.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``AimDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_aim_position(self) -> Vector2:
        """Reads the aim position.

        :returns: Value of the AimPosition property, of type Vector2.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``AimPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_angular_velocity(self) -> float:
        """Reads the angular velocity.

        :returns: Value of the AngularVelocity property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_bounciness(self) -> float:
        """Reads the bounce coefficient.

        :returns: Value of the Bounciness property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_carrier(self) -> PlayerRef:
        """Reads the reference to whoever is carrying the target.

        :returns: Value of the Carrier property, of type PlayerRef.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``Carrier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_collision_enabled(self) -> bool:
        """Reads whether collisions are enabled for the object.

        :returns: Value of the CollisionEnabled property, of type Boolean.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_color(self) -> Color:
        """Reads the object's color.

        :returns: Value of the Color property, of type Color.

        Gunsaw prop — Game Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_current_vehicle(self) -> EntityRef:
        """Reads the reference to the current vehicle.

        :returns: Value of the CurrentVehicle property, of type EntityRef.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``CurrentVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_current_weapon(self) -> str:
        """Reads the current weapon.

        :returns: Value of the CurrentWeapon property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``CurrentWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_damage_multiplier(self) -> float:
        """Reads the outgoing damage multiplier.

        :returns: Value of the DamageMultiplier property, of type Float.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``DamageMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_damage_received_multiplier(self) -> float:
        """Reads the incoming damage multiplier.

        :returns: Value of the DamageReceivedMultiplier property, of type Float.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``DamageReceivedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_deaths(self) -> int:
        """Reads the number of deaths.

        :returns: Value of the Deaths property, of type Integer.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``Deaths``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_enabled(self) -> bool:
        """Reads whether the object is enabled.

        :returns: Value of the Enabled property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_facing_direction(self) -> float:
        """Reads the direction the character faces.

        :returns: Value of the FacingDirection property, of type Float.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``FacingDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_friction(self) -> float:
        """Reads the friction coefficient.

        :returns: Value of the Friction property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_grabbed_by(self) -> EntityRef:
        """Reads the reference to whoever grabbed the target.

        :returns: Value of the GrabbedBy property, of type EntityRef.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``GrabbedBy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_gravity_multiplier(self) -> float:
        """Reads the player's gravity multiplier.

        :returns: Value of the GravityMultiplier property, of type Float.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``GravityMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_gravity_scale(self) -> float:
        """Reads the gravity scale of the physics body.

        :returns: Value of the GravityScale property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_headshots(self) -> int:
        """Reads the number of headshots.

        :returns: Value of the Headshots property, of type Integer.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``Headshots``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_health(self) -> float:
        """Reads the current health.

        :returns: Value of the Health property, of type Float.

        Gunsaw prop — Game Property, operation ``Health``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_input_enabled(self) -> bool:
        """Reads whether player input is enabled.

        :returns: Value of the InputEnabled property, of type Boolean.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``InputEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_inventory(self) -> list[Any]:
        """Reads the inventory and equipment.

        :returns: Value of the Inventory property, of type Array.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``Inventory``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_invulnerable(self) -> bool:
        """Reads whether the player is invulnerable.

        :returns: Value of the Invulnerable property, of type Boolean.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``Invulnerable``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_alive(self) -> bool:
        """Reads whether the target is alive.

        :returns: Value of the IsAlive property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsAlive``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_carried(self) -> bool:
        """Reads whether the target is being carried.

        :returns: Value of the IsCarried property, of type Boolean.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``IsCarried``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_conscious(self) -> bool:
        """Reads whether the target is conscious.

        :returns: Value of the IsConscious property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsConscious``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_grabbed(self) -> bool:
        """Reads whether the target is grabbed.

        :returns: Value of the IsGrabbed property, of type Boolean.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``IsGrabbed``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_grounded(self) -> bool:
        """Reads whether the character is grounded.

        :returns: Value of the IsGrounded property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsGrounded``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_in_vehicle(self) -> bool:
        """Reads whether the character is in a vehicle.

        :returns: Value of the IsInVehicle property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsInVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_observer(self) -> bool:
        """Reads whether observer mode is active.

        :returns: Value of the IsObserver property, of type Boolean.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``IsObserver``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_jump_multiplier(self) -> float:
        """Reads the jump multiplier.

        :returns: Value of the JumpMultiplier property, of type Float.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``JumpMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_kills(self) -> int:
        """Reads the number of kills.

        :returns: Value of the Kills property, of type Integer.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``Kills``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_lives_remaining(self) -> int:
        """Reads the remaining lives.

        :returns: Value of the LivesRemaining property, of type Integer.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``LivesRemaining``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_magazine_ammo(self) -> int:
        """Reads the ammunition count in the current magazine.

        :returns: Value of the MagazineAmmo property, of type Integer.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``MagazineAmmo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_mass(self) -> float:
        """Reads the mass of the physics body.

        :returns: Value of the Mass property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_max_health(self) -> float:
        """Reads the maximum health.

        :returns: Value of the MaxHealth property, of type Float.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``MaxHealth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_name(self) -> str:
        """Reads the target's name.

        :returns: Value of the Name property, of type String.

        Gunsaw prop — Game Property, operation ``Name``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_object_type(self) -> str:
        """Reads the object's game type.

        :returns: Value of the ObjectType property, of type String.

        Gunsaw prop — Game Property, operation ``ObjectType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_opacity(self) -> float:
        """Reads the object's opacity.

        :returns: Value of the Opacity property, of type Float.

        Gunsaw prop — Game Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_physics_enabled(self) -> bool:
        """Reads whether physics simulation is enabled for the body.

        :returns: Value of the PhysicsEnabled property, of type Boolean.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_position(self) -> Vector2:
        """Reads the position in world coordinates.

        :returns: Value of the Position property, of type Vector2.

        Gunsaw prop — Game Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_rotation(self) -> float:
        """Reads the rotation angle.

        :returns: Value of the Rotation property, of type Float.

        Gunsaw prop — Game Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_scale(self) -> float:
        """Reads the object's scale.

        :returns: Value of the Scale property, of type Float.

        Gunsaw prop — Game Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_species(self) -> str:
        """Reads the character species.

        :returns: Value of the Species property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``Species``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_speed_multiplier(self) -> float:
        """Reads the movement speed multiplier.

        :returns: Value of the SpeedMultiplier property, of type Float.

        Available for PlayerRef.

        Gunsaw prop — Game Property, operation ``SpeedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_tags(self) -> list[Any]:
        """Reads the object's tags.

        :returns: Value of the Tags property, of type Array.

        Gunsaw prop — Game Property, operation ``Tags``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_team(self) -> str:
        """Reads the team.

        :returns: Value of the Team property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``Team``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_velocity(self) -> Vector2:
        """Reads the linear velocity.

        :returns: Value of the Velocity property, of type Vector2.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_visible(self) -> bool:
        """Reads the object's visibility.

        :returns: Value of the Visible property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...

class NpcRef:
    def activate(self, *, on_error: Callable[[], None] = ...) -> None:
        """Activates the game object.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def add_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Adds a tag to the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``AddTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def apply_force(self, force: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies force to a physics body.

        :param force: Force vector to apply.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyForce``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def apply_impulse(self, impulse: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies an instantaneous impulse to a physics body.

        :param impulse: Impulse vector to apply.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyImpulse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def apply_torque(self, torque: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies torque to a physics body.

        :param torque: Amount of torque.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyTorque``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def attach(self, anchor: PlayerRef | NpcRef | EntityRef | None, /, *, on_error: Callable[[], None] = ...) -> None:
        """Attaches a physics body to the specified target.

        :param anchor: Reference to the other body. None attaches this body to the world.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Attach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def clear_target(self, *, on_error: Callable[[], None] = ...) -> None:
        """Clears the NPC's target.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``ClearTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def clone(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> EntityRef:
        """Clones an object at the given position and returns a reference to the copy.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: EntityRef for the newly created object.

        Gunsaw prop — Entity Action, operation ``Clone``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def damage(self, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Reduces the target's health.

        :param amount: Amount of damage to deal.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def deactivate(self, *, on_error: Callable[[], None] = ...) -> None:
        """Deactivates the game object.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Deactivate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def destroy(self, *, on_error: Callable[[], None] = ...) -> None:
        """Removes an object created by the logic system.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def detach(self, *, on_error: Callable[[], None] = ...) -> None:
        """Detaches the physics body.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Detach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def heal(self, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Restores the target's health.

        :param amount: Amount of health to restore.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def look_at(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Locks the NPC's gaze on a world position and turns the NPC toward it.

        :param position: World position to follow. A variable or value reference updates each logic tick.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAt``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_at_angle(self, angle: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Locks the NPC's gaze at a world angle and turns the NPC toward it.

        :param angle: World angle in degrees. Use 0 for right, 90 for up, and 180 for left.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtAngle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_at_angle_smooth(self, angle: float, /, *, duration: float = ..., curve: str = ..., on_error: Callable[[], None] = ...) -> None:
        """Smoothly turns the NPC's gaze to a world angle and holds it there.

        :param angle: World angle in degrees. Use 0 for right, 90 for up, and 180 for left.
        :param duration: Duration in seconds.
        :param curve: Easing curve. Use Linear, EaseIn, EaseOut, or EaseInOut.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtAngleSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_at_smooth(self, position: Vector2, /, *, duration: float = ..., curve: str = ..., on_error: Callable[[], None] = ...) -> None:
        """Smoothly turns the NPC's gaze toward a world position and keeps following it.

        :param position: World position to follow. A variable or value reference updates each logic tick.
        :param duration: Duration in seconds.
        :param curve: Easing curve. Use Linear, EaseIn, EaseOut, or EaseInOut.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_unlock(self, *, on_error: Callable[[], None] = ...) -> None:
        """Returns control of the NPC's gaze and facing to its normal behavior.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookUnlock``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def move_to(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Moves the NPC toward a position using direct movement.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``MoveTo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def move_to_with_ai(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Moves the NPC toward a position using AI movement.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``MoveToWithAI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def remove_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Removes a tag from the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``RemoveTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def set_aggression(self, aggressive: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables aggressive behavior for the NPC.

        :param aggressive: Whether to enable aggressive behavior for the NPC.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetAggression``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_ai_enabled(self, enabled: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables the NPC's AI.

        :param enabled: Whether to enable the NPC's AI.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetAIEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_angular_velocity(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the angular velocity.

        :param value: New value for the AngularVelocity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_bounciness(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the bounce coefficient.

        :param value: New value for the Bounciness property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_collision_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether collisions are enabled for the object.

        :param value: New value for the CollisionEnabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_color(self, value: Color, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's color.

        :param value: New value for the Color property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether the object is enabled.

        :param value: New value for the Enabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_facing_direction(self, direction: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the direction the NPC faces.

        :param direction: Facing direction. Use -1 for left or 1 for right.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetFacingDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_friction(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the friction coefficient.

        :param value: New value for the Friction property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_gravity_scale(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the gravity scale of the physics body.

        :param value: New value for the GravityScale property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_health(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the current health.

        :param value: New value for the Health property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Health``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_mass(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the mass of the physics body.

        :param value: New value for the Mass property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_opacity(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's opacity.

        :param value: New value for the Opacity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_physics_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether physics simulation is enabled for the body.

        :param value: New value for the PhysicsEnabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_position(self, value: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the position in world coordinates.

        :param value: New value for the Position property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_rotation(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the rotation angle.

        :param value: New value for the Rotation property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_scale(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's scale.

        :param value: New value for the Scale property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_target(self, target: PlayerRef | NpcRef | EntityRef, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the NPC's target.

        :param target: Reference to the NPC's new target.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_team(self, team: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the NPC's team.

        :param team: Team name.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_velocity(self, value: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the linear velocity.

        :param value: New value for the Velocity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_visible(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's visibility.

        :param value: New value for the Visible property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_weapon(self, weapon: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the NPC's weapon.

        :param weapon: Name of the NPC's weapon.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def stop_moving(self, *, on_error: Callable[[], None] = ...) -> None:
        """Stops the NPC's current movement command.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``StopMoving``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def watch_collisions(self, enabled: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables collision tracking for the body.

        :param enabled: Whether to track collisions.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``WatchCollisions``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def get_aim_direction(self) -> Vector2:
        """Reads the aim direction.

        :returns: Value of the AimDirection property, of type Vector2.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``AimDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_aim_position(self) -> Vector2:
        """Reads the aim position.

        :returns: Value of the AimPosition property, of type Vector2.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``AimPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_angular_velocity(self) -> float:
        """Reads the angular velocity.

        :returns: Value of the AngularVelocity property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_bounciness(self) -> float:
        """Reads the bounce coefficient.

        :returns: Value of the Bounciness property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_collision_enabled(self) -> bool:
        """Reads whether collisions are enabled for the object.

        :returns: Value of the CollisionEnabled property, of type Boolean.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_color(self) -> Color:
        """Reads the object's color.

        :returns: Value of the Color property, of type Color.

        Gunsaw prop — Game Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_current_vehicle(self) -> EntityRef:
        """Reads the reference to the current vehicle.

        :returns: Value of the CurrentVehicle property, of type EntityRef.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``CurrentVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_current_weapon(self) -> str:
        """Reads the current weapon.

        :returns: Value of the CurrentWeapon property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``CurrentWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_enabled(self) -> bool:
        """Reads whether the object is enabled.

        :returns: Value of the Enabled property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_facing_direction(self) -> float:
        """Reads the direction the character faces.

        :returns: Value of the FacingDirection property, of type Float.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``FacingDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_friction(self) -> float:
        """Reads the friction coefficient.

        :returns: Value of the Friction property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_gravity_scale(self) -> float:
        """Reads the gravity scale of the physics body.

        :returns: Value of the GravityScale property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_health(self) -> float:
        """Reads the current health.

        :returns: Value of the Health property, of type Float.

        Gunsaw prop — Game Property, operation ``Health``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_alive(self) -> bool:
        """Reads whether the target is alive.

        :returns: Value of the IsAlive property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsAlive``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_conscious(self) -> bool:
        """Reads whether the target is conscious.

        :returns: Value of the IsConscious property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsConscious``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_grounded(self) -> bool:
        """Reads whether the character is grounded.

        :returns: Value of the IsGrounded property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsGrounded``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_in_vehicle(self) -> bool:
        """Reads whether the character is in a vehicle.

        :returns: Value of the IsInVehicle property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsInVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_magazine_ammo(self) -> int:
        """Reads the ammunition count in the current magazine.

        :returns: Value of the MagazineAmmo property, of type Integer.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``MagazineAmmo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_mass(self) -> float:
        """Reads the mass of the physics body.

        :returns: Value of the Mass property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_max_health(self) -> float:
        """Reads the maximum health.

        :returns: Value of the MaxHealth property, of type Float.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``MaxHealth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_name(self) -> str:
        """Reads the target's name.

        :returns: Value of the Name property, of type String.

        Gunsaw prop — Game Property, operation ``Name``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_object_type(self) -> str:
        """Reads the object's game type.

        :returns: Value of the ObjectType property, of type String.

        Gunsaw prop — Game Property, operation ``ObjectType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_opacity(self) -> float:
        """Reads the object's opacity.

        :returns: Value of the Opacity property, of type Float.

        Gunsaw prop — Game Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_physics_enabled(self) -> bool:
        """Reads whether physics simulation is enabled for the body.

        :returns: Value of the PhysicsEnabled property, of type Boolean.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_position(self) -> Vector2:
        """Reads the position in world coordinates.

        :returns: Value of the Position property, of type Vector2.

        Gunsaw prop — Game Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_rotation(self) -> float:
        """Reads the rotation angle.

        :returns: Value of the Rotation property, of type Float.

        Gunsaw prop — Game Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_scale(self) -> float:
        """Reads the object's scale.

        :returns: Value of the Scale property, of type Float.

        Gunsaw prop — Game Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_species(self) -> str:
        """Reads the character species.

        :returns: Value of the Species property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``Species``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_tags(self) -> list[Any]:
        """Reads the object's tags.

        :returns: Value of the Tags property, of type Array.

        Gunsaw prop — Game Property, operation ``Tags``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_team(self) -> str:
        """Reads the team.

        :returns: Value of the Team property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``Team``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_velocity(self) -> Vector2:
        """Reads the linear velocity.

        :returns: Value of the Velocity property, of type Vector2.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_visible(self) -> bool:
        """Reads the object's visibility.

        :returns: Value of the Visible property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...

class EntityRef:
    def activate(self, *, on_error: Callable[[], None] = ...) -> None:
        """Activates the game object.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def add_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Adds a tag to the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``AddTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def apply_force(self, force: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies force to a physics body.

        :param force: Force vector to apply.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyForce``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def apply_impulse(self, impulse: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies an instantaneous impulse to a physics body.

        :param impulse: Impulse vector to apply.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyImpulse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def apply_torque(self, torque: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Applies torque to a physics body.

        :param torque: Amount of torque.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyTorque``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def attach(self, anchor: PlayerRef | NpcRef | EntityRef | None, /, *, on_error: Callable[[], None] = ...) -> None:
        """Attaches a physics body to the specified target.

        :param anchor: Reference to the other body. None attaches this body to the world.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Attach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def clear_target(self, *, on_error: Callable[[], None] = ...) -> None:
        """Clears the NPC's target.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``ClearTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def clone(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> EntityRef:
        """Clones an object at the given position and returns a reference to the copy.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: EntityRef for the newly created object.

        Gunsaw prop — Entity Action, operation ``Clone``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def damage(self, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Reduces the target's health.

        :param amount: Amount of damage to deal.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def deactivate(self, *, on_error: Callable[[], None] = ...) -> None:
        """Deactivates the game object.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Deactivate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def destroy(self, *, on_error: Callable[[], None] = ...) -> None:
        """Removes an object created by the logic system.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def detach(self, *, on_error: Callable[[], None] = ...) -> None:
        """Detaches the physics body.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Detach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def heal(self, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Restores the target's health.

        :param amount: Amount of health to restore.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def look_at(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Locks the NPC's gaze on a world position and turns the NPC toward it.

        :param position: World position to follow. A variable or value reference updates each logic tick.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAt``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_at_angle(self, angle: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Locks the NPC's gaze at a world angle and turns the NPC toward it.

        :param angle: World angle in degrees. Use 0 for right, 90 for up, and 180 for left.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtAngle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_at_angle_smooth(self, angle: float, /, *, duration: float = ..., curve: str = ..., on_error: Callable[[], None] = ...) -> None:
        """Smoothly turns the NPC's gaze to a world angle and holds it there.

        :param angle: World angle in degrees. Use 0 for right, 90 for up, and 180 for left.
        :param duration: Duration in seconds.
        :param curve: Easing curve. Use Linear, EaseIn, EaseOut, or EaseInOut.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtAngleSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_at_smooth(self, position: Vector2, /, *, duration: float = ..., curve: str = ..., on_error: Callable[[], None] = ...) -> None:
        """Smoothly turns the NPC's gaze toward a world position and keeps following it.

        :param position: World position to follow. A variable or value reference updates each logic tick.
        :param duration: Duration in seconds.
        :param curve: Easing curve. Use Linear, EaseIn, EaseOut, or EaseInOut.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def look_unlock(self, *, on_error: Callable[[], None] = ...) -> None:
        """Returns control of the NPC's gaze and facing to its normal behavior.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookUnlock``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def move_to(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Moves the NPC toward a position using direct movement.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``MoveTo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def move_to_with_ai(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Moves the NPC toward a position using AI movement.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``MoveToWithAI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def remove_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Removes a tag from the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``RemoveTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def set_aggression(self, aggressive: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables aggressive behavior for the NPC.

        :param aggressive: Whether to enable aggressive behavior for the NPC.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetAggression``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_ai_enabled(self, enabled: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables the NPC's AI.

        :param enabled: Whether to enable the NPC's AI.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetAIEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_angular_velocity(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the angular velocity.

        :param value: New value for the AngularVelocity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_bounciness(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the bounce coefficient.

        :param value: New value for the Bounciness property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_collision_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether collisions are enabled for the object.

        :param value: New value for the CollisionEnabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_color(self, value: Color, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's color.

        :param value: New value for the Color property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether the object is enabled.

        :param value: New value for the Enabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_facing_direction(self, direction: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the direction the NPC faces.

        :param direction: Facing direction. Use -1 for left or 1 for right.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetFacingDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_friction(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the friction coefficient.

        :param value: New value for the Friction property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_gravity_scale(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the gravity scale of the physics body.

        :param value: New value for the GravityScale property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_health(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the current health.

        :param value: New value for the Health property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Health``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_mass(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the mass of the physics body.

        :param value: New value for the Mass property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_opacity(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's opacity.

        :param value: New value for the Opacity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_physics_enabled(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets whether physics simulation is enabled for the body.

        :param value: New value for the PhysicsEnabled property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_position(self, value: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the position in world coordinates.

        :param value: New value for the Position property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_rotation(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the rotation angle.

        :param value: New value for the Rotation property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_scale(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's scale.

        :param value: New value for the Scale property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_target(self, target: PlayerRef | NpcRef | EntityRef, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the NPC's target.

        :param target: Reference to the NPC's new target.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_team(self, team: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the NPC's team.

        :param team: Team name.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def set_velocity(self, value: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the linear velocity.

        :param value: New value for the Velocity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_visible(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's visibility.

        :param value: New value for the Visible property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_weapon(self, weapon: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the NPC's weapon.

        :param weapon: Name of the NPC's weapon.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def stop_moving(self, *, on_error: Callable[[], None] = ...) -> None:
        """Stops the NPC's current movement command.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``StopMoving``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def watch_collisions(self, enabled: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables collision tracking for the body.

        :param enabled: Whether to track collisions.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``WatchCollisions``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def get_aim_direction(self) -> Vector2:
        """Reads the aim direction.

        :returns: Value of the AimDirection property, of type Vector2.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``AimDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_aim_position(self) -> Vector2:
        """Reads the aim position.

        :returns: Value of the AimPosition property, of type Vector2.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``AimPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_angular_velocity(self) -> float:
        """Reads the angular velocity.

        :returns: Value of the AngularVelocity property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_bounciness(self) -> float:
        """Reads the bounce coefficient.

        :returns: Value of the Bounciness property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_collision_enabled(self) -> bool:
        """Reads whether collisions are enabled for the object.

        :returns: Value of the CollisionEnabled property, of type Boolean.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_color(self) -> Color:
        """Reads the object's color.

        :returns: Value of the Color property, of type Color.

        Gunsaw prop — Game Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_current_vehicle(self) -> EntityRef:
        """Reads the reference to the current vehicle.

        :returns: Value of the CurrentVehicle property, of type EntityRef.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``CurrentVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_current_weapon(self) -> str:
        """Reads the current weapon.

        :returns: Value of the CurrentWeapon property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``CurrentWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_enabled(self) -> bool:
        """Reads whether the object is enabled.

        :returns: Value of the Enabled property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_facing_direction(self) -> float:
        """Reads the direction the character faces.

        :returns: Value of the FacingDirection property, of type Float.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``FacingDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_friction(self) -> float:
        """Reads the friction coefficient.

        :returns: Value of the Friction property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_gravity_scale(self) -> float:
        """Reads the gravity scale of the physics body.

        :returns: Value of the GravityScale property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_health(self) -> float:
        """Reads the current health.

        :returns: Value of the Health property, of type Float.

        Gunsaw prop — Game Property, operation ``Health``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_alive(self) -> bool:
        """Reads whether the target is alive.

        :returns: Value of the IsAlive property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsAlive``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_conscious(self) -> bool:
        """Reads whether the target is conscious.

        :returns: Value of the IsConscious property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsConscious``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_grounded(self) -> bool:
        """Reads whether the character is grounded.

        :returns: Value of the IsGrounded property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsGrounded``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_is_in_vehicle(self) -> bool:
        """Reads whether the character is in a vehicle.

        :returns: Value of the IsInVehicle property, of type Boolean.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``IsInVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_magazine_ammo(self) -> int:
        """Reads the ammunition count in the current magazine.

        :returns: Value of the MagazineAmmo property, of type Integer.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``MagazineAmmo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_mass(self) -> float:
        """Reads the mass of the physics body.

        :returns: Value of the Mass property, of type Float.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_max_health(self) -> float:
        """Reads the maximum health.

        :returns: Value of the MaxHealth property, of type Float.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``MaxHealth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_name(self) -> str:
        """Reads the target's name.

        :returns: Value of the Name property, of type String.

        Gunsaw prop — Game Property, operation ``Name``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_object_type(self) -> str:
        """Reads the object's game type.

        :returns: Value of the ObjectType property, of type String.

        Gunsaw prop — Game Property, operation ``ObjectType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_opacity(self) -> float:
        """Reads the object's opacity.

        :returns: Value of the Opacity property, of type Float.

        Gunsaw prop — Game Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_physics_enabled(self) -> bool:
        """Reads whether physics simulation is enabled for the body.

        :returns: Value of the PhysicsEnabled property, of type Boolean.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_position(self) -> Vector2:
        """Reads the position in world coordinates.

        :returns: Value of the Position property, of type Vector2.

        Gunsaw prop — Game Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_rotation(self) -> float:
        """Reads the rotation angle.

        :returns: Value of the Rotation property, of type Float.

        Gunsaw prop — Game Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_scale(self) -> float:
        """Reads the object's scale.

        :returns: Value of the Scale property, of type Float.

        Gunsaw prop — Game Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_species(self) -> str:
        """Reads the character species.

        :returns: Value of the Species property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``Species``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_tags(self) -> list[Any]:
        """Reads the object's tags.

        :returns: Value of the Tags property, of type Array.

        Gunsaw prop — Game Property, operation ``Tags``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_team(self) -> str:
        """Reads the team.

        :returns: Value of the Team property, of type String.

        Available for a player or character body.

        Gunsaw prop — Game Property, operation ``Team``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_velocity(self) -> Vector2:
        """Reads the linear velocity.

        :returns: Value of the Velocity property, of type Vector2.

        Requires a target with a physics body.

        Gunsaw prop — Game Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_visible(self) -> bool:
        """Reads the object's visibility.

        :returns: Value of the Visible property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...

class PropRef:
    def activate(self, value: Any, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sends an activation ID to the selected prop.

        :param value: Integer prop activation ID.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Prop Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def add_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Adds a tag to the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``AddTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def clone(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> EntityRef:
        """Clones an object at the given position and returns a reference to the copy.

        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: EntityRef for the newly created object.

        Gunsaw prop — Entity Action, operation ``Clone``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def damage(self, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Reduces the target's health.

        :param amount: Amount of damage to deal.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def deactivate(self, *, on_error: Callable[[], None] = ...) -> None:
        """Deactivates the game object.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Deactivate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def destroy(self, *, on_error: Callable[[], None] = ...) -> None:
        """Removes an object created by the logic system.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def heal(self, amount: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Restores the target's health.

        :param amount: Amount of health to restore.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def remove_tag(self, position: Vector2, /, *, on_error: Callable[[], None] = ...) -> None:
        """Removes a tag from the object.

        :param position: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``RemoveTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def set_color(self, value: Color, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's color.

        :param value: New value for the Color property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_enabled(self, value: Any, /, *, on_error: Callable[[], None] = ...) -> None:
        """Enables or disables the selected prop.

        :param value: Whether to enable the prop.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Prop Action, operation ``SetEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_message(self, value: Any, /, *, on_error: Callable[[], None] = ...) -> None:
        """Replaces the text on a prop that supports messages.

        :param value: New message text.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Prop Action, operation ``SetMessage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_info_screen_text(self, value: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the text displayed by an Info Screen.

        :param value: New value for the InfoScreenText property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``InfoScreenText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_message_text(self, value: str, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the text of the message prop.

        :param value: New value for the MessageText property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``MessageText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_opacity(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's opacity.

        :param value: New value for the Opacity property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_scale(self, value: float, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's scale.

        :param value: New value for the Scale property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_visible(self, value: bool, /, *, on_error: Callable[[], None] = ...) -> None:
        """Sets the object's visibility.

        :param value: New value for the Visible property.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_color(self) -> Color:
        """Reads the object's color.

        :returns: Value of the Color property, of type Color.

        Gunsaw prop — Game Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_enabled(self) -> bool:
        """Reads whether the object is enabled.

        :returns: Value of the Enabled property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_info_screen_text(self) -> str:
        """Reads the text displayed by an Info Screen.

        :returns: Value of the InfoScreenText property, of type String.

        Available for PropRef.

        Gunsaw prop — Game Property, operation ``InfoScreenText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_message_text(self) -> str:
        """Reads the text of the message prop.

        :returns: Value of the MessageText property, of type String.

        Available for PropRef.

        Gunsaw prop — Game Property, operation ``MessageText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_name(self) -> str:
        """Reads the target's name.

        :returns: Value of the Name property, of type String.

        Gunsaw prop — Game Property, operation ``Name``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_object_type(self) -> str:
        """Reads the object's game type.

        :returns: Value of the ObjectType property, of type String.

        Gunsaw prop — Game Property, operation ``ObjectType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_opacity(self) -> float:
        """Reads the object's opacity.

        :returns: Value of the Opacity property, of type Float.

        Gunsaw prop — Game Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_position(self) -> Vector2:
        """Reads the position in world coordinates.

        :returns: Value of the Position property, of type Vector2.

        Gunsaw prop — Game Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_rotation(self) -> float:
        """Reads the rotation angle.

        :returns: Value of the Rotation property, of type Float.

        Gunsaw prop — Game Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_scale(self) -> float:
        """Reads the object's scale.

        :returns: Value of the Scale property, of type Float.

        Gunsaw prop — Game Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_tags(self) -> list[Any]:
        """Reads the object's tags.

        :returns: Value of the Tags property, of type Array.

        Gunsaw prop — Game Property, operation ``Tags``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_uid(self) -> str:
        """Reads the object's map UID.

        :returns: Value of the UID property, of type String.

        Available for PropRef.

        Gunsaw prop — Game Property, operation ``UID``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_visible(self) -> bool:
        """Reads the object's visibility.

        :returns: Value of the Visible property, of type Boolean.

        Gunsaw prop — Game Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...

class Vector2:
    ...

class Color:
    ...

class ExecutionRef:
    ...

class _Hud:
    def close_ui(self, recipient: Any = ..., /, *, audience: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Closes the custom user interface for the selected audience.

        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param audience: HUD audience, for example All, Player, or Team.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Close UI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def create(self, content: Any = ..., recipient: Any = ..., /, *, kind: Any = ..., audience: Any = ..., anchor: Any = ..., position: Any = ..., size: Any = ..., color: Any = ..., opacity: Any = ..., font_size: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Creates a HUD element with the specified ID and audience.

        :param content: Element content. Its meaning depends on the HUD element kind.
        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param kind: HUD element kind, for example Text or Button.
        :param audience: HUD audience, for example All, Player, or Team.
        :param anchor: Screen anchor for the HUD element, for example TopLeft.
        :param position: HUD element offset from its anchor.
        :param size: Width and height.
        :param color: HUD element color.
        :param opacity: HUD element opacity from 0 to 1.
        :param font_size: HUD text size.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def destroy(self, *, on_error: Callable[[], None] = ...) -> None:
        """Removes the HUD element with the specified ID.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hide(self, *, on_error: Callable[[], None] = ...) -> None:
        """Hides an existing HUD element.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Hide``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def open_ui(self, recipient: Any = ..., /, *, audience: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Opens the custom user interface for the selected audience.

        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param audience: HUD audience, for example All, Player, or Team.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Open UI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def show(self, *, on_error: Callable[[], None] = ...) -> None:
        """Shows an existing HUD element.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Show``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def update(self, content: Any = ..., recipient: Any = ..., /, *, kind: Any = ..., audience: Any = ..., anchor: Any = ..., position: Any = ..., size: Any = ..., color: Any = ..., opacity: Any = ..., font_size: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Updates the content and appearance of an existing HUD element.

        :param content: New element content. Its meaning depends on the HUD element kind.
        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param kind: HUD element kind, for example Text or Button.
        :param audience: HUD audience, for example All, Player, or Team.
        :param anchor: Screen anchor for the HUD element, for example TopLeft.
        :param position: HUD element offset from its anchor.
        :param size: Width and height.
        :param color: HUD element color.
        :param opacity: HUD element opacity from 0 to 1.
        :param font_size: HUD text size.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Update``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...

class _Sound:
    def play(self, recipient: Any = ..., position: Vector2 | None = ..., /, *, asset: Any = ..., mode: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Starts playing a supported sound.

        :param recipient: Extra prop field. Usually left empty for this operation.
        :param position: Sound source position in world coordinates for 3D mode.
        :param asset: Name of a sound or particle asset supported by the game.
        :param mode: Playback mode, 2D or 3D.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``Play``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def set_pitch(self, value: Any, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the pitch of the sound with the specified ID.

        :param value: New pitch factor.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``SetPitch``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def set_volume(self, value: Any, /, *, on_error: Callable[[], None] = ...) -> None:
        """Changes the volume of the sound with the specified ID.

        :param value: New volume.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``SetVolume``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def stop(self, *, on_error: Callable[[], None] = ...) -> None:
        """Stops the sound with the specified ID.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``Stop``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...

class _Effect:
    def create(self, recipient: Any, position: Vector2, duration: float, /, *, asset: Any = ..., on_error: Callable[[], None] = ...) -> None:
        """Starts a supported particle effect at the specified position.

        :param recipient: Recipient of the effect, if specified.
        :param position: Point in world coordinates.
        :param duration: Effect lifetime in seconds.
        :param asset: Name of a sound or particle asset supported by the game.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Effect, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def destroy(self, *, on_error: Callable[[], None] = ...) -> None:
        """Removes a running effect by ID.

        :param on_error: Game function with no parameters to call through the prop's error output.
        :returns: No game value is returned.

        Gunsaw prop — Effect, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...

class _Message:
    def send(self, text: str, display: Literal['Chat', 'Screen'] = ...) -> None:
        """Updates the selected Message prop's text and sends it.

        :param text: System message text. It can be computed at runtime.
        :param display: Literal display mode. Use Chat for system chat or Screen for a timed screen message.

        All sends using the same ID in a map must use the same display mode.

        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...

class Game:
    def __init__(self) -> None:
        """Creates an API object for registering map logic.
        """
        ...
    @overload
    @staticmethod
    def variable(initial: _T, *, scope: Literal['player', 'Player'], type: None = ...) -> _OwnedVariable[PlayerRef, _T]:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: _T, *, scope: Literal['entity', 'Entity'], type: None = ...) -> _OwnedVariable[EntityRef, _T]:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: _T, *, scope: Literal['map', 'Map', 'round', 'Round', 'local', 'Local', 'event', 'Event'] = ..., type: None = ...) -> _T:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['Integer'], scope: _SharedScope = ...) -> int:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['Float'], scope: _SharedScope = ...) -> float:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['Boolean'], scope: _SharedScope = ...) -> bool:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['String'], scope: _SharedScope = ...) -> str:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['Array'], scope: _SharedScope = ...) -> list[Any]:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['Dictionary'], scope: _SharedScope = ...) -> dict[Any, Any]:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['PlayerRef'], scope: _SharedScope = ...) -> PlayerRef:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['NpcRef'], scope: _SharedScope = ...) -> NpcRef:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['EntityRef'], scope: _SharedScope = ...) -> EntityRef:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['PropRef'], scope: _SharedScope = ...) -> PropRef:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['Vector2'], scope: _SharedScope = ...) -> Vector2:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['Color'], scope: _SharedScope = ...) -> Color:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, type: Literal['ExecutionRef'], scope: _SharedScope = ...) -> ExecutionRef:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    @staticmethod
    def variable(initial: Any, *, scope: str = ..., type: str | type | None = ...) -> Any:
        """Declares a typed game variable with an initial value.

        :param initial: Value used when the variable is created or reset.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :param type: Gunsaw type name or the corresponding Python type.
        :returns: A compiled variable, or storage indexed by owner.

        The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

        Gunsaw prop — Variable.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    def custom_mode(self, *, disable_auto_restart: bool = ..., disable_gun_game: bool = ..., disable_prop_hunt: bool = ..., disable_scoring: bool = ..., disable_win_conditions: bool = ...) -> None:
        """Configures built-in round mechanics for a custom game mode.

        :param disable_auto_restart: Disable automatic round restart.
        :param disable_gun_game: Disable the built-in Gun Game mode.
        :param disable_prop_hunt: Disable the built-in Prop Hunt mode.
        :param disable_scoring: Disable default scoring.
        :param disable_win_conditions: Disable the default win-condition checks.

        Gunsaw prop — Custom Game Mode.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def entity_template(self, prefab: str, *, kind: str = ..., team: str = ...) -> EntityTemplate:
        """Declares a template for spawning an NPC or crate.

        :param prefab: Name of a supported prefab.
        :param kind: Template kind, npc or crate.
        :param team: Default team name.
        :returns: Template for ``game.entity_spawn(...)``.

        Gunsaw prop — Entity Template.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def function(self, handler: _Handler) -> _Handler:
        """Registers a game function that other handlers can call.

        :param handler: Function declared with def, with parameter and return type annotations.
        :returns: The supplied function.

        Gunsaw prop — Function.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#functions>`_
        """
        ...
    def on(self, event: str) -> _Decorator:
        """Subscribes a function to a built-in or custom event.

        :param event: Use start, load, a built-in event name such as player.died or before.damage, or a custom event name.
        :returns: Decorator that registers the handler.

        Built-in event handlers receive values by parameter name. Custom event arguments are passed in the order supplied to emit.

        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#events>`_
        """
        ...
    def on_addon(self, addon: str, *, arguments: int = ...) -> _Decorator:
        """Subscribes a function to an event from an installed add-on.

        :param addon: Registered add-on event ID.
        :param arguments: Number of event arguments, from 0 to 3.
        :returns: Decorator that registers the handler.

        Gunsaw prop — Addon Event.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#addon-integration>`_
        """
        ...
    def on_change(self, variable: str, *, scope: str = ...) -> _Decorator:
        """Subscribes a function to changes in a game variable.

        :param variable: Name of a declared variable.
        :param scope: Storage scope. Use map, round, local, event, player, or entity.
        :returns: Decorator that registers the handler.

        The handler can receive name, previous, and current. Player and entity scopes also provide the owner.

        Gunsaw prop — Variable Event.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#events>`_
        """
        ...
    def on_detector(self, detector: int, *, when: Literal['enter', 'leave'] = ...) -> _Decorator:
        """Subscribes a function to entry into or exit from a detector area.

        :param detector: Nonnegative detector ID in the map.
        :param when: Use enter or leave.
        :returns: Decorator that registers the handler.

        The handler can receive player, entity, count, and occupied.

        Gunsaw prop — Detector Event.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#detectors>`_
        """
        ...
    def on_hud(self, element: int) -> _Decorator:
        """Subscribes a function to a HUD element click.

        :param element: HUD element ID.
        :returns: Decorator that registers the handler.

        The handler can receive player and element.

        Gunsaw prop — HUD Event.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def on_input(self, action: int, key: str, *, mode: str = ..., negative: str | None = ...) -> _Decorator:
        """Creates a custom input action and binds it to a handler.

        :param action: Nonnegative action ID.
        :param key: Primary key.
        :param mode: Use pressed, released, held, or axis.
        :param negative: Second key for axis mode. It must differ from key.
        :returns: Decorator that registers the handler.

        The handler can receive player, action, and value.

        Gunsaw prop — Custom Input.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#custom-input>`_
        """
        ...
    def on_interact(self, prompt: str, *, position: tuple[float, float], radius: float = ..., cooldown: int = ..., team: str = ..., condition: bool | str | Callable[..., bool] = ..., enabled: bool = ..., visible: bool = ...) -> _Decorator:
        """Creates a world interaction point and binds it to a handler.

        :param prompt: Prompt text shown to the player.
        :param position: World coordinate pair (x, y).
        :param radius: Interaction radius from 0.1 to 32 world units.
        :param cooldown: Reuse delay from 0 to 3,600 seconds. Use -1 for a one-time interaction.
        :param team: Team allowed to interact. Use an empty string to allow all teams.
        :param condition: Boolean, map expression, or lambda evaluated before the interaction.
        :param enabled: Whether the interaction is enabled.
        :param visible: Whether to show the prompt.
        :returns: Decorator that registers the handler.

        Gunsaw prop — Interaction.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#interaction>`_
        """
        ...
    def on_signal(self, signal: int, *, mode: str = ...) -> _Decorator:
        """Subscribes a function to a legacy logic signal.

        :param signal: Nonnegative legacy signal ID.
        :param mode: Use rising_edge, falling_edge, any_change, or every_high_tick.
        :returns: Decorator that registers the handler.

        Gunsaw prop — On Signal.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
        """
        ...
    def on_timer(self, name: str, *, when: Literal['tick', 'finished'] = ...) -> _Decorator:
        """Registers a handler for a timer tick or completion.

        :param name: Name of the declared timer.
        :param when: Use tick for a logic tick or finished for completion.
        :returns: Decorator that registers the handler.

        Gunsaw prop — Timer.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def rule(self, name: str, value: Any) -> None:
        """Sets a game rule for the map.

        :param name: Rule name from the Game Rule list.
        :param value: Rule value. The accepted type and range depend on the rule.

        Gunsaw prop — Game Rule.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def timer(self, name: str, seconds: float | Callable[[], float]) -> None:
        """Declares a map timer that can be started with start_timer.

        :param name: Unique timer name.
        :param seconds: Duration from 0 to 86,400 game seconds, or a zero-argument lambda that computes the duration.

        Gunsaw prop — Timer.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def abs(self, value: Any, **fields: Any) -> Any:
        """Returns the absolute value of a number.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Abs``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def acos(self, value: Any, **fields: Any) -> Any:
        """Computes the arccosine of the argument in radians.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Acos``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def action(self, prop: str, **fields: Any) -> None:
        """Inserts a logic prop with the specified type and fields.

        :param prop: Prop type key, for example PlayerAction.
        :param fields: Extra keyword arguments or fields for the corresponding prop.

        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#control-flow>`_
        """
        ...
    def addon_action(self, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., addon: str = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Executes an operation from an installed add-on.

        :param arg1: First input. Its type and whether it is required depend on the operation.
        :param arg2: Second input. Its type and whether it is required depend on the operation.
        :param arg3: Third input. Its type and whether it is required depend on the operation.
        :param addon: Registered operation ID in plugin.guid/name@version format.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Addon Action.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#addon-integration>`_
        """
        ...
    def addon_property(self, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., addon: str = ..., **fields: Any) -> Any:
        """Reads a property registered by an installed add-on.

        :param arg1: First input. Its type and whether it is required depend on the operation.
        :param arg2: Second input. Its type and whether it is required depend on the operation.
        :param arg3: Third input. Its type and whether it is required depend on the operation.
        :param addon: Registered operation ID in plugin.guid/name@version format.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Addon Property.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#addon-integration>`_
        """
        ...
    def addon_query(self, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., addon: str = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> Any:
        """Runs a query against an installed add-on and returns the result.

        :param arg1: First input. Its type and whether it is required depend on the operation.
        :param arg2: Second input. Its type and whether it is required depend on the operation.
        :param arg3: Third input. Its type and whether it is required depend on the operation.
        :param addon: Registered operation ID in plugin.guid/name@version format.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Addon Query.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#addon-integration>`_
        """
        ...
    def approximately_equal(self, a: Any, b: Any, **fields: Any) -> bool:
        """Compares two numbers using Gunsaw's absolute tolerance of 0.00001.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Compare, operation ``ApproximatelyEqual``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def array_clear(self, collection: Any, **fields: Any) -> None:
        """Removes every element from an existing array.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Array, operation ``Clear``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_contains(self, collection: Any, value: Any, **fields: Any) -> bool:
        """Checks whether the array contains a value.

        :param collection: Source game array or dictionary, depending on the operation.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Array, operation ``Contains``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_copy(self, collection: Any, **fields: Any) -> list[Any]:
        """Creates a new array containing the source array's current elements.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Array, operation ``Copy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_create(self, **fields: Any) -> list[Any]:
        """Creates an empty game array.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Array, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_get(self, collection: Any, index: int, **fields: Any) -> Any:
        """Reads an array element by its zero-based index.

        :param collection: Source game array or dictionary, depending on the operation.
        :param index: Zero-based item index.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Array, operation ``Get``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_index_of(self, collection: Any, value: Any, **fields: Any) -> int:
        """Finds the first match and returns its index, or -1 if absent.

        :param collection: Source game array or dictionary, depending on the operation.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Index of the first match, or -1 if the item is absent.

        Gunsaw prop — Array, operation ``IndexOf``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_insert(self, collection: Any, index: int, value: Any, **fields: Any) -> None:
        """Inserts an element at the given index and shifts subsequent elements.

        :param collection: Source game array or dictionary, depending on the operation.
        :param index: Zero-based item index.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Array, operation ``Insert``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_length(self, collection: Any, **fields: Any) -> int:
        """Returns the number of elements in the array.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Array, operation ``Length``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_pop(self, collection: Any, **fields: Any) -> Any:
        """Removes and returns the last element. An empty array raises an error.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Array, operation ``Pop``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_push(self, collection: Any, value: Any, **fields: Any) -> None:
        """Appends an element to an existing array.

        :param collection: Source game array or dictionary, depending on the operation.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Array, operation ``Push``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_remove_at(self, collection: Any, index: int, **fields: Any) -> Any:
        """Removes and returns the element at the given index.

        :param collection: Source game array or dictionary, depending on the operation.
        :param index: Zero-based item index.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Array, operation ``RemoveAt``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_remove_value(self, collection: Any, value: Any, **fields: Any) -> bool:
        """Removes the first matching value and reports whether it was found.

        :param collection: Source game array or dictionary, depending on the operation.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Array, operation ``RemoveValue``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_reverse(self, collection: Any, **fields: Any) -> None:
        """Reverses the elements of an existing array in place.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Array, operation ``Reverse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_set(self, collection: Any, index: int, value: Any, **fields: Any) -> None:
        """Replaces the element at the given index without changing the array's length.

        :param collection: Source game array or dictionary, depending on the operation.
        :param index: Zero-based item index.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Array, operation ``Set``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_shuffle(self, collection: Any, **fields: Any) -> None:
        """Shuffles the elements of an existing array in place.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Array, operation ``Shuffle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_slice(self, collection: Any, start: Any, count: int, **fields: Any) -> list[Any]:
        """Creates a new array with the requested number of elements starting at the given index.

        :param collection: Source game array or dictionary, depending on the operation.
        :param start: Zero-based start index.
        :param count: Number of items or characters.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Array, operation ``Slice``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_sort(self, collection: Any, **fields: Any) -> None:
        """Sorts the elements of an existing array using Gunsaw's ordering.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Array, operation ``Sort``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def asin(self, value: Any, **fields: Any) -> Any:
        """Computes the arcsine of the argument in radians.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Asin``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def atan(self, value: Any, **fields: Any) -> Any:
        """Computes the arctangent of the argument in radians.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Atan``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def atan2(self, y: Any, x: Any, **fields: Any) -> float:
        """Computes the angle in radians from y and x, accounting for the quadrant.

        :param y: Vertical component.
        :param x: Horizontal component.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Math, operation ``Atan2``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def boolean_to_signal(self, active: Any, signal: int, **fields: Any) -> None:
        """Sends a Boolean state to a legacy logic channel.

        :param active: Boolean signal state.
        :param signal: Nonnegative legacy signal ID.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Boolean To Signal.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
        """
        ...
    def camera_follow_entity(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Makes the recipient's camera follow an object.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Reference to the object the camera should follow.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``FollowEntity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_reset(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Returns the game camera to its normal controls.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``Reset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_set_position(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Moves the recipient's camera to a world position.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Point in world coordinates.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SetPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_set_zoom(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the recipient's camera zoom.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Camera zoom factor.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SetZoom``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_shake(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Shakes the camera for the specified duration.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Camera shake strength.
        :param extra_value: Duration in seconds.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``Shake``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_smooth_position(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Moves the recipient's camera smoothly to the specified position.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Point in world coordinates.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SmoothPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_smooth_reset(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Returns the camera smoothly to its normal controls.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SmoothReset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_smooth_zoom(self, *, recipient: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes the recipient's camera zoom smoothly.

        :param recipient: Player to receive the command. None sends the command to everyone.
        :param value: Camera zoom factor.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Camera, operation ``SmoothZoom``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def cancel_execution(self, execution: ExecutionRef, **fields: Any) -> None:
        """Cancels the active execution context referenced by an ExecutionRef.

        :param execution: ExecutionRef for the execution context.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Cancel Execution.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def ceil(self, value: Any, **fields: Any) -> Any:
        """Rounds a number up to a whole-number value.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Ceil``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def clamp(self, value: Any, minimum: Any, maximum: Any, **fields: Any) -> Any:
        """Clamps a value to the specified interval.

        :param value: Value read or written by the operation.
        :param minimum: Lower bound.
        :param maximum: Upper bound. It must be at least the lower bound.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Clamp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color(self, red: Any, green: Any, blue: Any, **fields: Any) -> Color:
        """Creates a color from red, green, and blue channels with alpha set to 1.

        :param red: Red channel in the range 0–1.
        :param green: Green channel in the range 0–1.
        :param blue: Blue channel in the range 0–1.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Color, operation ``Compose``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_alpha(self, color: Color, **fields: Any) -> float:
        """Reads the Alpha channel of the color.

        :param color: Source RGBA color.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Color, operation ``GetAlpha``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_blue(self, color: Color, **fields: Any) -> float:
        """Reads the Blue channel of the color.

        :param color: Source RGBA color.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Color, operation ``GetBlue``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_green(self, color: Color, **fields: Any) -> float:
        """Reads the Green channel of the color.

        :param color: Source RGBA color.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Color, operation ``GetGreen``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_red(self, color: Color, **fields: Any) -> float:
        """Reads the Red channel of the color.

        :param color: Source RGBA color.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Color, operation ``GetRed``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_lerp(self, a: Any, b: Any, fraction: Any, **fields: Any) -> Color:
        """Blends two colors, clamping the interpolation factor to 0–1.

        :param a: First operand.
        :param b: Second operand.
        :param fraction: Interpolation factor.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Color, operation ``Lerp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_alpha(self, color: Color, value: Any, **fields: Any) -> Color:
        """Creates a color with a new Alpha channel value in the range 0–1.

        :param color: Source RGBA color.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Color, operation ``WithAlpha``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_blue(self, color: Color, value: Any, **fields: Any) -> Color:
        """Creates a color with a new Blue channel value in the range 0–1.

        :param color: Source RGBA color.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Color, operation ``WithBlue``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_green(self, color: Color, value: Any, **fields: Any) -> Color:
        """Creates a color with a new Green channel value in the range 0–1.

        :param color: Source RGBA color.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Color, operation ``WithGreen``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_red(self, color: Color, value: Any, **fields: Any) -> Color:
        """Creates a color with a new Red channel value in the range 0–1.

        :param color: Source RGBA color.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Color, operation ``WithRed``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def compare_and_set(self, variable: Any, expected: Any, replacement: Any) -> bool:
        """Writes a new value only if the current value matches the expected one.

        :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.
        :param expected: Value to compare atomically with the current value.
        :param replacement: Value to write if the comparison matches.
        :returns: True if the comparison matched and the value was written.

        Both expected and replacement must have the same game type as the variable.

        Gunsaw prop — Modify Variable, operation ``CompareExchange``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['PlayerRef'], **fields: Any) -> PlayerRef:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['NpcRef'], **fields: Any) -> NpcRef:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['EntityRef'], **fields: Any) -> EntityRef:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: EntityRef for the newly created object.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['PropRef'], **fields: Any) -> PropRef:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Vector2'], **fields: Any) -> Vector2:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Color'], **fields: Any) -> Color:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['ExecutionRef'], **fields: Any) -> ExecutionRef:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Reference to the current execution context.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Integer'], **fields: Any) -> int:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Float'], **fields: Any) -> float:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Boolean'], **fields: Any) -> bool:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['String'], **fields: Any) -> str:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: String.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Array'], **fields: Any) -> list[Any]:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Dictionary'], **fields: Any) -> dict[Any, Any]:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game dictionary.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Literal['Null'], **fields: Any) -> None:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def constant(self, value: Any, type: Any, **fields: Any) -> Any:
        """Creates a constant of the specified game type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Constant.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['PlayerRef'], **fields: Any) -> PlayerRef:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['NpcRef'], **fields: Any) -> NpcRef:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['EntityRef'], **fields: Any) -> EntityRef:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: EntityRef for the newly created object.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['PropRef'], **fields: Any) -> PropRef:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Vector2'], **fields: Any) -> Vector2:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Color'], **fields: Any) -> Color:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game RGBA color.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['ExecutionRef'], **fields: Any) -> ExecutionRef:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Reference to the current execution context.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Integer'], **fields: Any) -> int:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Float'], **fields: Any) -> float:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Boolean'], **fields: Any) -> bool:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['String'], **fields: Any) -> str:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: String.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Array'], **fields: Any) -> list[Any]:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Dictionary'], **fields: Any) -> dict[Any, Any]:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game dictionary.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Literal['Null'], **fields: Any) -> None:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    @overload
    def convert(self, value: Any, type: Any, **fields: Any) -> Any:
        """Converts a value to a compatible Gunsaw type.

        :param value: Value read or written by the operation.
        :param type: Gunsaw type name or the corresponding Python type.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Convert.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    def cos(self, value: Any, **fields: Any) -> Any:
        """Computes the cosine of an angle in radians.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Cos``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def current_execution(self, **fields: Any) -> ExecutionRef:
        """Gets a reference to the current game execution context.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Reference to the current execution context.

        Gunsaw prop — Get Execution.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def debug(self, value: Any) -> None:
        """Writes a value to the log and debug screen.

        :param value: Value to display.

        Gunsaw prop — Debug, operation ``Value``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
        """
        ...
    def debug_context(self, **fields: Any) -> None:
        """Logs information about the current execution context.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Debug, operation ``Context``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
        """
        ...
    def debug_format(self, value: Any, format: str, **fields: Any) -> None:
        """Logs a value using the specified format.

        :param value: Value read or written by the operation.
        :param format: Format used to log the value.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Debug, operation ``Format``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
        """
        ...
    def debug_variables(self, **fields: Any) -> None:
        """Logs the current variable values.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Debug, operation ``Variables``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
        """
        ...
    def delta_time(self, **fields: Any) -> float:
        """Reads the duration of the current logic tick in seconds.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Get Delta Time.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def detector_count(self, detector: int, **fields: Any) -> int:
        """Reads the number of players or objects inside the detector.

        :param detector: Nonnegative detector ID in the map.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Detector State, operation ``Count``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#detectors>`_
        """
        ...
    def detector_occupied(self, detector: int, **fields: Any) -> bool:
        """Checks whether at least one target is inside the detector.

        :param detector: Nonnegative detector ID in the map.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Detector State, operation ``IsOccupied``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#detectors>`_
        """
        ...
    def dict_clear(self, collection: Any, **fields: Any) -> None:
        """Removes all key-value pairs from an existing dictionary.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Dictionary, operation ``Clear``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_contains_key(self, collection: Any, key: Any, **fields: Any) -> bool:
        """Checks whether the dictionary contains a key.

        :param collection: Source game array or dictionary, depending on the operation.
        :param key: Entry key.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Dictionary, operation ``ContainsKey``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_copy(self, collection: Any, **fields: Any) -> dict[Any, Any]:
        """Creates a new dictionary with the source dictionary's current entries.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game dictionary.

        Gunsaw prop — Dictionary, operation ``Copy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_count(self, collection: Any, **fields: Any) -> int:
        """Returns the number of entries.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Dictionary, operation ``Count``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_create(self, **fields: Any) -> dict[Any, Any]:
        """Creates an empty game dictionary.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game dictionary.

        Gunsaw prop — Dictionary, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_get(self, collection: Any, key: Any, **fields: Any) -> Any:
        """Reads the value for a key. A missing key raises an error.

        :param collection: Source game array or dictionary, depending on the operation.
        :param key: Entry key.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Dictionary, operation ``Get``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_get_or_default(self, collection: Any, key: Any, default: Any = ..., **fields: Any) -> Any:
        """Reads the value for a key or returns the supplied default.

        :param collection: Source game array or dictionary, depending on the operation.
        :param key: Entry key.
        :param default: Value to return when the key is absent.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value for the key, or default if the entry is absent.

        Gunsaw prop — Dictionary, operation ``GetOrDefault``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_keys(self, collection: Any, **fields: Any) -> list[Any]:
        """Creates an array of the dictionary's current keys.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Dictionary, operation ``Keys``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_remove(self, collection: Any, key: Any, **fields: Any) -> bool:
        """Removes the entry for a key and reports whether it was found.

        :param collection: Source game array or dictionary, depending on the operation.
        :param key: Entry key.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Dictionary, operation ``Remove``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_set(self, collection: Any, key: Any, value: Any, **fields: Any) -> None:
        """Adds a key-value pair or replaces the value for an existing key.

        :param collection: Source game array or dictionary, depending on the operation.
        :param key: Entry key.
        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Dictionary, operation ``Set``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dict_values(self, collection: Any, **fields: Any) -> list[Any]:
        """Creates an array of the dictionary's current values.

        :param collection: Source game array or dictionary, depending on the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Dictionary, operation ``Values``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def effect(self, effect: int) -> _Effect:
        """Selects a particle effect ID to create or remove.

        :param effect: Nonnegative effect ID.
        :returns: Object with methods for controlling the selected effect.

        Gunsaw prop — Effect.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def effect_create(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Starts a supported particle effect at the specified position.

        :param arg1: Recipient of the effect, if specified.
        :param arg2: Point in world coordinates.
        :param arg3: Effect lifetime in seconds.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Effect, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def effect_destroy(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Removes a running effect by ID.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Effect, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def emit(self, event: str, *values: Any) -> None:
        """Emits a custom map event.

        :param event: Custom event name.
        :param values: Positional arguments for the event handler.

        Gunsaw prop — Emit Event.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#custom-events>`_
        """
        ...
    def emit_signal(self, signal: int) -> None:
        """Sends a pulse to a legacy logic channel.

        :param signal: Nonnegative legacy signal ID.

        Gunsaw prop — Emit Signal.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
        """
        ...
    def entity_activate(self, *, template_or_entity: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Activates the game object.

        :param template_or_entity: Reference to the target object.
        :param position: Point in world coordinates.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_add_tag(self, *, template_or_entity: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Adds a tag to the object.

        :param template_or_entity: Reference to the target object.
        :param position: Object tag.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``AddTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_clone(self, entity: EntityRef, position: Vector2, *, on_error: Callable[[], None] = ..., **fields: Any) -> EntityRef:
        """Clones an object at the given position and returns a reference to the copy.

        :param entity: Reference to the object to copy.
        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: EntityRef for the newly created object.

        Gunsaw prop — Entity Action, operation ``Clone``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_damage(self, *, template_or_entity: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Reduces the target's health.

        :param template_or_entity: Reference to the target object.
        :param position: Amount of damage to deal.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_deactivate(self, *, template_or_entity: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Deactivates the game object.

        :param template_or_entity: Reference to the target object.
        :param position: Point in world coordinates.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Deactivate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_destroy(self, *, template_or_entity: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Removes an object created by the logic system.

        :param template_or_entity: Reference to the target object.
        :param position: Point in world coordinates.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_heal(self, *, template_or_entity: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Restores the target's health.

        :param template_or_entity: Reference to the target object.
        :param position: Amount of health to restore.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_remove_tag(self, *, template_or_entity: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Removes a tag from the object.

        :param template_or_entity: Reference to the target object.
        :param position: Object tag.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Entity Action, operation ``RemoveTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_spawn(self, template: EntityTemplate | int, position: Vector2, *, on_error: Callable[[], None] = ..., **fields: Any) -> EntityRef:
        """Creates an object from a declared template and returns its reference.

        :param template: Template from ``game.entity_template(...)`` or its numeric ID.
        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: EntityRef for the newly created object.

        Gunsaw prop — Entity Action, operation ``Spawn``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def event_cancel(self, **fields: Any) -> None:
        """Cancels the current Before event.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Use in a before.* event handler.

        Gunsaw prop — Event Control, operation ``Cancel``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
        """
        ...
    def event_set_amount(self, amount: Any, **fields: Any) -> None:
        """Replaces the damage amount in a before.damage handler.

        :param amount: Quantity in the units used by the action.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Use in a before.* event handler.

        Gunsaw prop — Event Control, operation ``SetAmount``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
        """
        ...
    def event_set_position(self, position: Vector2, **fields: Any) -> None:
        """Replaces the spawn position in a before.respawn handler.

        :param position: Point in world coordinates.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Use in a before.* event handler.

        Gunsaw prop — Event Control, operation ``SetPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
        """
        ...
    def execution_to_signal(self, signal: int, **fields: Any) -> None:
        """Sends a legacy signal pulse when the execution chain reaches this prop.

        :param signal: Nonnegative legacy signal ID.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Execution To Signal.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
        """
        ...
    def filter_owned_by(self, collection: Any, player: PlayerRef, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
        """Keeps only objects owned by the specified player.

        :param collection: Source game array or dictionary, depending on the operation.
        :param player: PlayerRef for the player.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Filter, operation ``OwnedBy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_state(self, collection: Any, state: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
        """Keeps only objects in the specified state.

        :param collection: Source game array or dictionary, depending on the operation.
        :param state: State to filter targets by.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Filter, operation ``State``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_tag(self, collection: Any, tag: str, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
        """Keeps only objects with the specified tag.

        :param collection: Source game array or dictionary, depending on the operation.
        :param tag: Object tag.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Filter, operation ``Tag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_team(self, collection: Any, team: str, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
        """Keeps only objects on the specified team.

        :param collection: Source game array or dictionary, depending on the operation.
        :param team: Team name.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Filter, operation ``Team``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_type(self, collection: Any, type: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
        """Keeps only objects of the specified type.

        :param collection: Source game array or dictionary, depending on the operation.
        :param type: Game type to filter targets by.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Filter, operation ``Type``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_within_box(self, collection: Any, center: Vector2, size: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
        """Keeps only objects within the specified rectangle.

        :param collection: Source game array or dictionary, depending on the operation.
        :param center: Center of the area in world coordinates.
        :param size: Rectangle dimensions in world units.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Filter, operation ``WithinBox``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_within_radius(self, collection: Any, center: Vector2, radius: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
        """Keeps only objects within the specified radius.

        :param collection: Source game array or dictionary, depending on the operation.
        :param center: Center of the area in world coordinates.
        :param radius: Circle radius in world units.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Filter, operation ``WithinRadius``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def floor(self, value: Any, **fields: Any) -> Any:
        """Rounds a number down to a whole-number value.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Floor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def game_add_score(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Adds the specified amount to the target's score.

        :param arg1: PlayerRef for the player.
        :param arg2: Number of points.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``AddScore``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_change_map(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Requests that the host load another map.

        :param arg1: Name of the map to load.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``ChangeMap``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_end_round(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Ends the current round under the map's rules.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``EndRound``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_reset_scores(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Resets the game scores.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``ResetScores``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_restart_level(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Restarts the current map.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``RestartLevel``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_restart_round(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Restarts the round.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``RestartRound``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_set_score(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the target's score.

        :param arg1: PlayerRef for the player.
        :param arg2: Number of points.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``SetScore``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_set_winner(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the round result or declares a draw.

        :param arg1: Winner as a player, array of winners, team name, or None.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``SetWinner``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_start_round(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Starts a new round under the map's rules.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Game Action, operation ``StartRound``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_time(self, **fields: Any) -> float:
        """Reads the current map's game time in seconds.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Get Game Time.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def get_delta_time(self, **fields: Any) -> float:
        """Reads the duration of the current logic tick in seconds.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Get Delta Time.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def get_game_time(self, **fields: Any) -> float:
        """Reads the current map's game time in seconds.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Get Game Time.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def get_property(self, target: Any, property: str, **fields: Any) -> Any:
        """Reads a property of a player, NPC, entity, or prop.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param property: Property name from the Game Property list.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Game Property.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def get_tick(self, **fields: Any) -> int:
        """Reads the current logic tick number.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Get Tick.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def hud(self, widget: int) -> _Hud:
        """Selects a HUD element to operate on.

        :param widget: Nonnegative HUD element ID.
        :returns: Object with methods for controlling the selected element.

        Gunsaw prop — HUD.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_close_ui(self, *, recipient: Any = ..., content: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Closes the custom user interface for the selected audience.

        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param content: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Close UI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_create(self, *, recipient: Any = ..., content: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Creates a HUD element with the specified ID and audience.

        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param content: Element content. Its meaning depends on the HUD element kind.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_destroy(self, *, recipient: Any = ..., content: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Removes the HUD element with the specified ID.

        :param recipient: Extra prop field. Usually left empty for this operation.
        :param content: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_hide(self, *, recipient: Any = ..., content: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Hides an existing HUD element.

        :param recipient: Extra prop field. Usually left empty for this operation.
        :param content: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Hide``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_open_ui(self, *, recipient: Any = ..., content: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Opens the custom user interface for the selected audience.

        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param content: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Open UI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_show(self, *, recipient: Any = ..., content: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Shows an existing HUD element.

        :param recipient: Extra prop field. Usually left empty for this operation.
        :param content: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Show``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_update(self, *, recipient: Any = ..., content: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Updates the content and appearance of an existing HUD element.

        :param recipient: Audience target. Use a player reference, team name, or None as appropriate for audience.
        :param content: New element content. Its meaning depends on the HUD element kind.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — HUD, operation ``Update``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def is_valid(self, reference: Any, **fields: Any) -> bool:
        """Checks whether a game reference points to a valid target.

        :param reference: Game reference to validate.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Is Valid.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def lerp(self, a: Any, b: Any, fraction: Any, **fields: Any) -> float:
        """Interpolates linearly between two numbers.

        :param a: First operand.
        :param b: Second operand.
        :param fraction: Interpolation factor.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Math, operation ``Lerp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def max(self, a: Any, b: Any, **fields: Any) -> Any:
        """Returns the larger of two numbers.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Max``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def message(self, message_id: int, /) -> _Message:
        """Selects a Message prop by its activation ID.

        :param message_id: Nonnegative literal activation ID.
        :returns: Message handle with a send method.

        The compiler reuses the matching Message prop or creates one on the first send.

        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def min(self, a: Any, b: Any, **fields: Any) -> Any:
        """Returns the smaller of two numbers.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Min``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def nand(self, a: Any, b: Any, **fields: Any) -> bool:
        """Returns False only when both arguments are true.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Boolean, operation ``Nand``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def nor(self, a: Any, b: Any, **fields: Any) -> bool:
        """Returns True only when both arguments are false.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Boolean, operation ``Nor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def npc_clear_target(self, *, npc: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Clears the NPC's target.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``ClearTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at(self, *, npc: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Locks the NPC's gaze on a world position and turns the NPC toward it.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param position: World position to follow. A variable or value reference updates each logic tick.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAt``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at_angle(self, *, npc: Any = ..., angle: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Locks the NPC's gaze at a world angle and turns the NPC toward it.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param angle: World angle in degrees. Use 0 for right, 90 for up, and 180 for left.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtAngle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at_angle_smooth(self, *, npc: Any = ..., angle: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Smoothly turns the NPC's gaze to a world angle and holds it there.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param angle: World angle in degrees. Use 0 for right, 90 for up, and 180 for left.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtAngleSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at_smooth(self, *, npc: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Smoothly turns the NPC's gaze toward a world position and keeps following it.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param position: World position to follow. A variable or value reference updates each logic tick.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookAtSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_unlock(self, *, npc: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Returns control of the NPC's gaze and facing to its normal behavior.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``LookUnlock``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_move_to(self, *, npc: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Moves the NPC toward a position using direct movement.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param position: Point in world coordinates.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``MoveTo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_move_to_with_ai(self, *, npc: Any = ..., position: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Moves the NPC toward a position using AI movement.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param position: Point in world coordinates.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``MoveToWithAI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_position(self, npc: NpcRef | EntityRef, position: Vector2, *, on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the position in world coordinates.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param position: Point in world coordinates.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def npc_set_aggression(self, *, npc: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Enables or disables aggressive behavior for the NPC.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param value: Whether to enable aggressive behavior for the NPC.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetAggression``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_ai_enabled(self, *, npc: Any = ..., enabled: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Enables or disables the NPC's AI.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param enabled: Whether to enable the NPC's AI.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetAIEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_facing_direction(self, *, npc: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the direction the NPC faces.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param value: Facing direction. Use -1 for left or 1 for right.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetFacingDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_target(self, *, npc: Any = ..., target: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the NPC's target.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param target: Reference to the NPC's new target.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_team(self, *, npc: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes the NPC's team.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param value: Team name.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_weapon(self, *, npc: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes the NPC's weapon.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param value: Name of the NPC's weapon.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``SetWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_stop_moving(self, *, npc: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Stops the NPC's current movement command.

        :param npc: NpcRef or EntityRef for the NPC body.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — NPC Action, operation ``StopMoving``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def overlap(self, center: Vector2, area: Any, layers: Any = ..., **fields: Any) -> list[Any]:
        """Returns objects within a circle or rectangle, subject to the layer mask.

        :param center: Center of the area in world coordinates.
        :param area: Circle radius or Vector2 containing the dimensions of a rectangle.
        :param layers: Integer Unity layer mask. Use an empty string for the default mask.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Overlap.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def physics_apply_force(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Applies force to a physics body.

        :param arg1: Reference to an object with a physics body.
        :param arg2: Force vector to apply.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyForce``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_apply_impulse(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Applies an instantaneous impulse to a physics body.

        :param arg1: Reference to an object with a physics body.
        :param arg2: Impulse vector to apply.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyImpulse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_apply_torque(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Applies torque to a physics body.

        :param arg1: Reference to an object with a physics body.
        :param arg2: Amount of torque.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``ApplyTorque``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_attach(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Attaches a physics body to the specified target.

        :param arg1: Reference to an object with a physics body.
        :param arg2: Reference to the other body. None attaches this body to the world.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Attach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_detach(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Detaches the physics body.

        :param arg1: Reference to an object with a physics body.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``Detach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_watch_collisions(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Enables or disables collision tracking for the body.

        :param arg1: Reference to an object with a physics body.
        :param arg2: Whether to track collisions.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Physics Action, operation ``WatchCollisions``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def player_apply_impulse(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Applies an impulse to the player's body.

        :param player: PlayerRef for the player.
        :param value: Impulse vector to apply to the body.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ApplyImpulse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_change_species(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes the player's character species.

        :param player: PlayerRef for the player.
        :param value: Name of the new character species.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ChangeSpecies``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_change_team(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Moves the player to another team.

        :param player: PlayerRef for the player.
        :param value: Team name.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ChangeTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_clear_inventory(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Clears the player's inventory.

        :param player: PlayerRef for the player.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ClearInventory``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_damage(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Deals damage to the specified player.

        :param player: PlayerRef for the player.
        :param value: Amount of damage to deal.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_damage_body_part(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Deals damage to the specified body part.

        :param player: PlayerRef for the player.
        :param value: Body part name or numeric ID.
        :param extra_value: Amount of damage to deal.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``DamageBodyPart``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_equip_weapon(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Equips the specified weapon for the player.

        :param player: PlayerRef for the player.
        :param value: Name of the weapon to equip.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``EquipWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_exit_vehicle(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Makes the player leave their vehicle.

        :param player: PlayerRef for the player.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ExitVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_force_release(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Makes the player release the object or character they are holding.

        :param player: PlayerRef for the player.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``ForceRelease``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_give_item(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Gives the player the specified quantity of items.

        :param player: PlayerRef for the player.
        :param value: Name of the item to give.
        :param extra_value: Item quantity.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``GiveItem``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_give_weapon(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Gives the specified weapon to the player.

        :param player: PlayerRef for the player.
        :param value: Name of the weapon to give.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``GiveWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_heal(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Restores the player's health.

        :param player: PlayerRef for the player.
        :param value: Amount of health to restore.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_kill(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Kills the specified player's character.

        :param player: PlayerRef for the player.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Kill``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_remove_item(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Removes the specified quantity of items from the player.

        :param player: PlayerRef for the player.
        :param value: Name of the item to remove.
        :param extra_value: Item quantity.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``RemoveItem``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_remove_weapon(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Removes the specified weapon from the player's inventory.

        :param player: PlayerRef for the player.
        :param value: Name of the weapon to remove.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``RemoveWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_respawn(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Respawns the player at the specified or default position.

        :param player: PlayerRef for the player.
        :param value: Respawn position. None uses the game's default. Available in multiplayer.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``Respawn``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_restore_body(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Restores the player's character body.

        :param player: PlayerRef for the player.
        :param value: Extra prop field. Usually left empty for this operation.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``RestoreBody``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_ammo(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the ammunition count for the specified weapon.

        :param player: PlayerRef for the player.
        :param value: Weapon name.
        :param extra_value: Amount of ammunition.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetAmmo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_consciousness(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the character's conscious state.

        :param player: PlayerRef for the player.
        :param value: True restores consciousness. False makes the character unconscious.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetConsciousness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_health(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the player's health.

        :param player: PlayerRef for the player.
        :param value: New health value.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetHealth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_lives(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the player's remaining lives.

        :param player: PlayerRef for the player.
        :param value: Number of remaining lives. Available in multiplayer.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetLives``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_loadout(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the player's loadout from an array.

        :param player: PlayerRef for the player.
        :param value: Loadout for the player.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetLoadout``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_modifier(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes a specific gameplay modifier for the player.

        :param player: PlayerRef for the player.
        :param value: Player modifier name, for example SpeedMultiplier.
        :param extra_value: New modifier value.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetModifier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_observer(self, *, player: Any = ..., value: Any = ..., extra_value: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes the player's observer mode.

        :param player: PlayerRef for the player.
        :param value: True enables observer mode. False disables it.
        :param extra_value: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Player Action, operation ``SetObserver``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def prop_activate(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sends an activation ID to the selected prop.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: Integer prop activation ID.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Prop Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def prop_set_enabled(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Enables or disables the selected prop.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: Whether to enable the prop.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Prop Action, operation ``SetEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def prop_set_message(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Replaces the text on a prop that supports messages.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New message text.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Prop Action, operation ``SetMessage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def query_alive_players(self, **fields: Any) -> list[PlayerRef]:
        """Collects references to players who are alive.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of PlayerRef values.

        Gunsaw prop — Query Players, operation ``AlivePlayers``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_all_entities(self, **fields: Any) -> list[EntityRef]:
        """Collects references to objects in the current scene.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of EntityRef values.

        Gunsaw prop — Query Entities and Props, operation ``AllEntities``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_all_players(self, **fields: Any) -> list[PlayerRef]:
        """Collects references to all players in the session.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of PlayerRef values.

        Gunsaw prop — Query Players, operation ``AllPlayers``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities(self, **fields: Any) -> list[EntityRef]:
        """Collects references to objects in the current scene.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of EntityRef values.

        Gunsaw prop — Query Entities and Props, operation ``AllEntities``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_by_tag(self, tag: str, **fields: Any) -> list[EntityRef]:
        """Collects objects with the specified tag.

        :param tag: Object tag.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of EntityRef values.

        Gunsaw prop — Query Entities and Props, operation ``EntitiesByTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_by_type(self, type: Any, **fields: Any) -> list[EntityRef]:
        """Collects objects of the specified type.

        :param type: Game type of the objects to find.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of EntityRef values.

        Gunsaw prop — Query Entities and Props, operation ``EntitiesByType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_in_area(self, center: Vector2, area: Any, **fields: Any) -> list[Any]:
        """Collects objects within a circle or rectangle.

        :param center: Center of the area in world coordinates.
        :param area: Circle radius or Vector2 containing the dimensions of a rectangle.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of game references to matching targets.

        Gunsaw prop — Query Entities and Props, operation ``EntitiesInArea``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_inventory(self, player: PlayerRef, **fields: Any) -> list[Any]:
        """Reads an array of the player's items and equipment.

        :param player: PlayerRef for the player.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — Query Inventory.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_npc_by_uid(self, uid: str, **fields: Any) -> list[NpcRef]:
        """Finds NPCs by map UID and returns an array of matches.

        :param uid: Persistent UID of the map object.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of NpcRef values.

        Gunsaw prop — Query Entities and Props, operation ``NpcByUID``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_npcs(self, **fields: Any) -> list[NpcRef]:
        """Collects references to NPCs in the current scene.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of NpcRef values.

        Gunsaw prop — Query NPCs.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_players(self, **fields: Any) -> list[PlayerRef]:
        """Collects references to all players in the session.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of PlayerRef values.

        Gunsaw prop — Query Players, operation ``AllPlayers``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_players_in_team(self, team: str, **fields: Any) -> list[PlayerRef]:
        """Collects references to players on the specified team.

        :param team: Team name.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of PlayerRef values.

        Gunsaw prop — Query Players, operation ``PlayersInTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_props_by_tag(self, tag: str, **fields: Any) -> list[PropRef]:
        """Collects references to props with the specified tag.

        :param tag: Object tag.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of PropRef values.

        Gunsaw prop — Query Entities and Props, operation ``PropsByTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_props_by_type(self, type: Any, **fields: Any) -> list[PropRef]:
        """Collects references to props of the specified type.

        :param type: Map prop type to find.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of PropRef values.

        Gunsaw prop — Query Entities and Props, operation ``PropsByType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_props_by_uid(self, uid: str, **fields: Any) -> list[PropRef]:
        """Finds props by UID and returns an array of matches.

        :param uid: Persistent UID of the map object.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of PropRef values.

        Gunsaw prop — Query Entities and Props, operation ``PropsByUID``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def random_float(self, minimum: Any, maximum: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> float:
        """Generates a random floating-point number. If the bounds are equal, returns that bound.

        :param minimum: Lower bound.
        :param maximum: Upper bound. It must be at least the lower bound.
        :param seed: Integer seed. None uses the map's shared random number generator.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Random, operation ``Float``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def random_int(self, minimum: Any, maximum: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> int:
        """Generates a random integer with both bounds inclusive.

        :param minimum: Lower bound.
        :param maximum: Upper bound. It must be at least the lower bound.
        :param seed: Integer seed. None uses the map's shared random number generator.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Random, operation ``Integer``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def random_integer(self, minimum: Any, maximum: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> int:
        """Generates a random integer with both bounds inclusive.

        :param minimum: Lower bound.
        :param maximum: Upper bound. It must be at least the lower bound.
        :param seed: Integer seed. None uses the map's shared random number generator.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Random, operation ``Integer``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def random_item(self, collection: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> Any:
        """Picks a random value from a nonempty collection.

        :param collection: Source game array or dictionary, depending on the operation.
        :param seed: Integer seed. None uses the map's shared random number generator.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Random, operation ``Item``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def raycast(self, origin: Vector2, direction: Vector2, distance: float, layers: int | str = ...) -> _RaycastHit:
        """Checks for the first collision along a ray.

        :param origin: Ray origin in world coordinates.
        :param direction: Direction vector. For angle-based operations, use the value specified by the method.
        :param distance: Maximum distance in world units.
        :param layers: Integer Unity layer mask. Use an empty string for the default mask.
        :returns: Result containing hit, entity, point, normal, and distance.

        Gunsaw prop — Raycast.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def read_signal(self, signal: int, **fields: Any) -> bool:
        """Reads the current Boolean state of a legacy signal.

        :param signal: Nonnegative legacy signal ID.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Read Signal.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
        """
        ...
    def reset(self, variable: Any) -> None:
        """Resets a game variable to its initial value.

        :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.

        Gunsaw prop — Modify Variable, operation ``Reset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    def reset_round_variables(self, **fields: Any) -> None:
        """Restores Round-scoped variables to their initial values.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Reset Round Variables.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def reset_timer(self, timer: str) -> None:
        """Restarts a running timer or clears a stopped timer.

        :param timer: Name of the declared timer.

        Gunsaw prop — Timer, operation ``Reset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def round(self, value: Any, **fields: Any) -> Any:
        """Rounds to the nearest whole-number value, choosing the even value on ties.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Round``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def round_end(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Ends the round.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Round Action, operation ``End``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_has_result(self, **fields: Any) -> bool:
        """Checks whether the round has a result.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Round State, operation ``HasResult``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_is_active(self, **fields: Any) -> bool:
        """Checks whether a round is in progress.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Round State, operation ``IsActive``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_number(self, **fields: Any) -> int:
        """Reads the current round number.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Round State, operation ``Number``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_restart(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Restarts the round.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Round Action, operation ``Restart``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_start(self, *, arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Starts the round.

        :param arg1: Extra prop field. Usually left empty for this operation.
        :param arg2: Extra prop field. Usually left empty for this operation.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Round Action, operation ``Start``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_time_remaining(self, **fields: Any) -> float:
        """Reads the game seconds remaining in the round.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Round State, operation ``TimeRemaining``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_winner(self, **fields: Any) -> Any:
        """Reads the winner of the round, if there is one.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Round State, operation ``Winner``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def sequence(self, *callbacks: Callable[[], None]) -> None:
        """Runs branches in the given order, waiting for each to finish.

        :param callbacks: Zero-argument game functions to run in order.

        Gunsaw prop — Sequence.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#control-flow>`_
        """
        ...
    def set_angular_velocity(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the angular velocity.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the AngularVelocity property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_bounciness(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the bounce coefficient.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Bounciness property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_collision_enabled(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets whether collisions are enabled for the object.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the CollisionEnabled property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_color(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the object's color.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Color property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_damage_multiplier(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the outgoing damage multiplier.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``DamageMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_damage_received_multiplier(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the incoming damage multiplier.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``DamageReceivedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_enabled(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets whether the object is enabled.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Enabled property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_friction(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the friction coefficient.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Friction property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_gravity_multiplier(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the player's gravity multiplier.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``GravityMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_gravity_scale(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the gravity scale of the physics body.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the GravityScale property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_health(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the current health.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Health property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Health``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_input_enabled(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets whether player input is enabled.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: True enables player input. False disables it.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``InputEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_invulnerable(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets whether the player is invulnerable.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: True grants invulnerability. False removes it.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Invulnerable``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_jump_multiplier(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the jump multiplier.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``JumpMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_mass(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the mass of the physics body.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Mass property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_max(self, variable: Any, value: Any) -> None:
        """Stores the larger of the current and supplied values.

        :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.
        :param value: Number to compare with the current value.

        Gunsaw prop — Modify Variable, operation ``Max``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    def set_info_screen_text(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the text displayed by an Info Screen.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the InfoScreenText property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``InfoScreenText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_message_text(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the text of the message prop.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the MessageText property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``MessageText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_min(self, variable: Any, value: Any) -> None:
        """Stores the smaller of the current and supplied values.

        :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.
        :param value: Number to compare with the current value.

        Gunsaw prop — Modify Variable, operation ``Min``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    def set_opacity(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the object's opacity.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Opacity property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_physics_enabled(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets whether physics simulation is enabled for the body.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the PhysicsEnabled property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_position(self, *, target: Any = ..., position: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the position in world coordinates.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param position: New value for the Position property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_rotation(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the rotation angle.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Rotation property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_scale(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the object's scale.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Scale property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_speed_multiplier(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the movement speed multiplier.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: Multiplier from 0 to 10. A value of 1 keeps the original magnitude, and 0 sets the multiplier to zero.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``SpeedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_velocity(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the linear velocity.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Velocity property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_visible(self, *, target: Any = ..., value: Any = ..., arg3: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Sets the object's visibility.

        :param target: Game reference to the target. Accepted types depend on the operation.
        :param value: New value for the Visible property.
        :param arg3: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Set Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def sign(self, value: Any, **fields: Any) -> Any:
        """Returns the sign as -1, 0, or 1.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Sign``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def signal_to_boolean(self, signal: int, **fields: Any) -> bool:
        """Reads the state of a legacy logic channel as a Boolean.

        :param signal: Nonnegative legacy signal ID.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Signal To Boolean.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
        """
        ...
    def sin(self, value: Any, **fields: Any) -> Any:
        """Computes the sine of an angle in radians.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Sin``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def sleep(self, seconds: float) -> None:
        """Pauses the current chain for the specified game time.

        :param seconds: Duration from 0 to 86,400 game seconds.

        Gunsaw prop — Sleep.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def sound(self, sound: int) -> _Sound:
        """Selects a sound ID for playback and control.

        :param sound: Nonnegative sound source ID.
        :returns: Object with methods for controlling the selected sound.

        Gunsaw prop — Sound.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound_play(self, *, recipient: Any = ..., position: Any = ..., volume: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Starts playing a supported sound.

        :param recipient: Extra prop field. Usually left empty for this operation.
        :param position: Sound source position in world coordinates for 3D mode.
        :param volume: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``Play``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound_set_pitch(self, *, recipient: Any = ..., position: Any = ..., volume: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes the pitch of the sound with the specified ID.

        :param recipient: New pitch factor.
        :param position: Point in world coordinates.
        :param volume: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``SetPitch``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound_set_volume(self, *, recipient: Any = ..., position: Any = ..., volume: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Changes the volume of the sound with the specified ID.

        :param recipient: New volume.
        :param position: Point in world coordinates.
        :param volume: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``SetVolume``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound_stop(self, *, recipient: Any = ..., position: Any = ..., volume: Any = ..., on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Stops the sound with the specified ID.

        :param recipient: Extra prop field. Usually left empty for this operation.
        :param position: Point in world coordinates.
        :param volume: Extra prop field. Usually left empty for this operation.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Sound, operation ``Stop``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sqrt(self, value: Any, **fields: Any) -> float:
        """Computes the square root of a nonnegative number.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Math, operation ``SquareRoot``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def start_timer(self, timer: str) -> None:
        """Starts the timer from its full duration.

        :param timer: Name of the declared timer.

        Gunsaw prop — Timer, operation ``Start``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def stop_timer(self, timer: str) -> None:
        """Stops the timer and preserves its remaining time.

        :param timer: Name of the declared timer.

        Gunsaw prop — Timer, operation ``Stop``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def tan(self, value: Any, **fields: Any) -> Any:
        """Computes the tangent of an angle in radians.

        :param value: Value read or written by the operation.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Value of the type specified by the selected operation.

        Gunsaw prop — Math, operation ``Tan``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def teleport_player(self, player: PlayerRef, position: Vector2, reset_velocity: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> None:
        """Moves the player to the specified world position.

        :param player: PlayerRef for the player.
        :param position: Point in world coordinates.
        :param reset_velocity: If True, reset the player's velocity when teleporting.
        :param on_error: Game function with no parameters to call through the prop's error output.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Teleport Player.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def text_join(self, collection: Any, separator: str, **fields: Any) -> str:
        """Joins the strings in an array using the specified separator.

        :param collection: Array of strings to join.
        :param separator: String delimiter.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: String.

        Gunsaw prop — String, operation ``Join``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def text_length(self, text: str, **fields: Any) -> int:
        """Returns the string length in UTF-16 code units.

        :param text: Input string.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — String, operation ``Length``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def text_replace(self, text: str, search: str, replacement: Any, **fields: Any) -> str:
        """Replaces every occurrence of a nonempty substring.

        :param text: Input string.
        :param search: Substring to search for.
        :param replacement: Text to substitute for each match.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: String.

        Gunsaw prop — String, operation ``Replace``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def text_split(self, text: str, separator: str, **fields: Any) -> list[Any]:
        """Splits a string at a nonempty separator and returns an array of the pieces.

        :param text: Input string.
        :param separator: String delimiter.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game array.

        Gunsaw prop — String, operation ``Split``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def text_substring(self, text: str, start: Any, count: int, **fields: Any) -> str:
        """Reads a substring by start position and length.

        :param text: Input string.
        :param start: Zero-based start index.
        :param count: Number of items or characters.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: String.

        Gunsaw prop — String, operation ``Substring``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def tick(self, **fields: Any) -> int:
        """Reads the current logic tick number.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Integer.

        Gunsaw prop — Get Tick.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def timer_remaining(self, timer: str) -> float:
        """Reads the remaining time on the timer.

        :param timer: Name of the declared timer.
        :returns: Remaining time in game seconds.

        Gunsaw prop — Timer.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def toggle(self, variable: Any) -> None:
        """Inverts a Boolean game variable.

        :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.

        Gunsaw prop — Modify Variable, operation ``Toggle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
        """
        ...
    def vector(self, x: Any, y: Any, **fields: Any) -> Vector2:
        """Creates a Vector2 from x and y components.

        :param x: Horizontal component.
        :param y: Vertical component.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Compose``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_add(self, a: Any, b: Any, **fields: Any) -> Vector2:
        """Adds two vectors component by component.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Add``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_angle(self, a: Any, b: Any, **fields: Any) -> float:
        """Returns the signed angle between two vectors in radians.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Vector, operation ``Angle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_distance(self, a: Any, b: Any, **fields: Any) -> float:
        """Returns the distance between two points.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Vector, operation ``Distance``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_divide(self, vector: Vector2, scalar: Any, **fields: Any) -> Vector2:
        """Divides both vector components by a nonzero number.

        :param vector: Source Vector2.
        :param scalar: Numeric factor.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Divide``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_dot(self, a: Any, b: Any, **fields: Any) -> float:
        """Computes the dot product of two vectors.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Vector, operation ``Dot``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_get_x(self, vector: Vector2, **fields: Any) -> float:
        """Reads the horizontal component of a Vector2.

        :param vector: Source Vector2.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Vector, operation ``GetX``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_get_y(self, vector: Vector2, **fields: Any) -> float:
        """Reads the vertical component of a Vector2.

        :param vector: Source Vector2.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Vector, operation ``GetY``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_length(self, vector: Vector2, **fields: Any) -> float:
        """Returns the vector's length.

        :param vector: Source Vector2.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Floating-point number.

        Gunsaw prop — Vector, operation ``Length``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_lerp(self, a: Any, b: Any, fraction: Any, **fields: Any) -> Vector2:
        """Interpolates linearly between two vectors component by component.

        :param a: First operand.
        :param b: Second operand.
        :param fraction: Interpolation factor.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Lerp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_multiply(self, vector: Vector2, scalar: Any, **fields: Any) -> Vector2:
        """Multiplies both vector components by a number.

        :param vector: Source Vector2.
        :param scalar: Numeric factor.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Multiply``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_normalize(self, vector: Vector2, **fields: Any) -> Vector2:
        """Returns a unit vector in the same direction. A zero vector stays zero.

        :param vector: Source Vector2.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Normalize``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_rotate(self, vector: Vector2, radians: Any, **fields: Any) -> Vector2:
        """Rotates the vector by the specified angle in radians.

        :param vector: Source Vector2.
        :param radians: Angle in radians.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Rotate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_subtract(self, a: Any, b: Any, **fields: Any) -> Vector2:
        """Subtracts one vector from another component by component.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Game Vector2 value.

        Gunsaw prop — Vector, operation ``Subtract``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def wait_event(self, event: str, timeout: float = ..., *, on_timeout: Callable[[], None] = ...) -> None:
        """Pauses the chain until a custom event arrives or the timeout expires.

        :param event: Name of the custom event to wait for.
        :param timeout: Timeout from 0 to 86,400 game seconds.
        :param on_timeout: Game function with no parameters to call when the timeout expires.

        Gunsaw prop — Wait Event.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#custom-events>`_
        """
        ...
    def wait_until(self, condition: Any, timeout: float, *, on_timeout: Callable[[], None] = ..., **fields: Any) -> None:
        """Pauses the current chain until the condition is true or the timeout expires.

        :param condition: Boolean condition. Wait operations reevaluate it on logic ticks.
        :param timeout: Timeout from 0 to 86,400 game seconds.
        :param on_timeout: Game function with no parameters to call when the timeout expires.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: No game value is returned.

        Gunsaw prop — Wait Until.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
        """
        ...
    def xnor(self, a: Any, b: Any, **fields: Any) -> bool:
        """Returns True when the Boolean arguments are equal.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Boolean, operation ``Xnor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def xor(self, a: Any, b: Any, **fields: Any) -> bool:
        """Returns True when exactly one argument is true.

        :param a: First operand.
        :param b: Second operand.
        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Boolean value.

        Gunsaw prop — Boolean, operation ``Xor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...

@overload
def variable(initial: _T, *, scope: Literal['player', 'Player'], type: None = ...) -> _OwnedVariable[PlayerRef, _T]:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: _T, *, scope: Literal['entity', 'Entity'], type: None = ...) -> _OwnedVariable[EntityRef, _T]:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: _T, *, scope: Literal['map', 'Map', 'round', 'Round', 'local', 'Local', 'event', 'Event'] = ..., type: None = ...) -> _T:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['Integer'], scope: _SharedScope = ...) -> int:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['Float'], scope: _SharedScope = ...) -> float:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['Boolean'], scope: _SharedScope = ...) -> bool:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['String'], scope: _SharedScope = ...) -> str:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['Array'], scope: _SharedScope = ...) -> list[Any]:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['Dictionary'], scope: _SharedScope = ...) -> dict[Any, Any]:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['PlayerRef'], scope: _SharedScope = ...) -> PlayerRef:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['NpcRef'], scope: _SharedScope = ...) -> NpcRef:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['EntityRef'], scope: _SharedScope = ...) -> EntityRef:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['PropRef'], scope: _SharedScope = ...) -> PropRef:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['Vector2'], scope: _SharedScope = ...) -> Vector2:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['Color'], scope: _SharedScope = ...) -> Color:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, type: Literal['ExecutionRef'], scope: _SharedScope = ...) -> ExecutionRef:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def variable(initial: Any, *, scope: str = ..., type: str | type | None = ...) -> Any:
    """Declares a typed game variable with an initial value.

    :param initial: Value used when the variable is created or reset.
    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :param type: Gunsaw type name or the corresponding Python type.
    :returns: A compiled variable, or storage indexed by owner.

    The map scope persists across rounds. The round scope resets on a new round. The local scope belongs to the current execution or function call. The event scope is shared by the event and the functions it calls. The player scope survives respawns. The entity scope lasts until the object is destroyed. Index a variable by its owner, for example ``score[player] += 1``.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...

def abs(value: Any, **fields: Any) -> Any:
    """Returns the absolute value of a number.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Abs``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def acos(value: Any, **fields: Any) -> Any:
    """Computes the arccosine of the argument in radians.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Acos``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def action(prop: str, **fields: Any) -> None:
    """Inserts a logic prop with the specified type and fields.

    :param prop: Prop type key, for example PlayerAction.
    :param fields: Extra keyword arguments or fields for the corresponding prop.

    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#control-flow>`_
    """
    ...
def addon_action(arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., addon: str = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> None:
    """Executes an operation from an installed add-on.

    :param arg1: First input. Its type and whether it is required depend on the operation.
    :param arg2: Second input. Its type and whether it is required depend on the operation.
    :param arg3: Third input. Its type and whether it is required depend on the operation.
    :param addon: Registered operation ID in plugin.guid/name@version format.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Addon Action.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#addon-integration>`_
    """
    ...
def addon_property(arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., addon: str = ..., **fields: Any) -> Any:
    """Reads a property registered by an installed add-on.

    :param arg1: First input. Its type and whether it is required depend on the operation.
    :param arg2: Second input. Its type and whether it is required depend on the operation.
    :param arg3: Third input. Its type and whether it is required depend on the operation.
    :param addon: Registered operation ID in plugin.guid/name@version format.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Addon Property.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#addon-integration>`_
    """
    ...
def addon_query(arg1: Any = ..., arg2: Any = ..., arg3: Any = ..., addon: str = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> Any:
    """Runs a query against an installed add-on and returns the result.

    :param arg1: First input. Its type and whether it is required depend on the operation.
    :param arg2: Second input. Its type and whether it is required depend on the operation.
    :param arg3: Third input. Its type and whether it is required depend on the operation.
    :param addon: Registered operation ID in plugin.guid/name@version format.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Addon Query.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#addon-integration>`_
    """
    ...
def approximately_equal(a: Any, b: Any, **fields: Any) -> bool:
    """Compares two numbers using Gunsaw's absolute tolerance of 0.00001.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Compare, operation ``ApproximatelyEqual``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def array_clear(collection: Any, **fields: Any) -> None:
    """Removes every element from an existing array.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Array, operation ``Clear``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_contains(collection: Any, value: Any, **fields: Any) -> bool:
    """Checks whether the array contains a value.

    :param collection: Source game array or dictionary, depending on the operation.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Array, operation ``Contains``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_copy(collection: Any, **fields: Any) -> list[Any]:
    """Creates a new array containing the source array's current elements.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Array, operation ``Copy``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_create(**fields: Any) -> list[Any]:
    """Creates an empty game array.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Array, operation ``Create``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_get(collection: Any, index: int, **fields: Any) -> Any:
    """Reads an array element by its zero-based index.

    :param collection: Source game array or dictionary, depending on the operation.
    :param index: Zero-based item index.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Array, operation ``Get``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_index_of(collection: Any, value: Any, **fields: Any) -> int:
    """Finds the first match and returns its index, or -1 if absent.

    :param collection: Source game array or dictionary, depending on the operation.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Index of the first match, or -1 if the item is absent.

    Gunsaw prop — Array, operation ``IndexOf``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_insert(collection: Any, index: int, value: Any, **fields: Any) -> None:
    """Inserts an element at the given index and shifts subsequent elements.

    :param collection: Source game array or dictionary, depending on the operation.
    :param index: Zero-based item index.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Array, operation ``Insert``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_length(collection: Any, **fields: Any) -> int:
    """Returns the number of elements in the array.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Array, operation ``Length``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_pop(collection: Any, **fields: Any) -> Any:
    """Removes and returns the last element. An empty array raises an error.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Array, operation ``Pop``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_push(collection: Any, value: Any, **fields: Any) -> None:
    """Appends an element to an existing array.

    :param collection: Source game array or dictionary, depending on the operation.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Array, operation ``Push``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_remove_at(collection: Any, index: int, **fields: Any) -> Any:
    """Removes and returns the element at the given index.

    :param collection: Source game array or dictionary, depending on the operation.
    :param index: Zero-based item index.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Array, operation ``RemoveAt``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_remove_value(collection: Any, value: Any, **fields: Any) -> bool:
    """Removes the first matching value and reports whether it was found.

    :param collection: Source game array or dictionary, depending on the operation.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Array, operation ``RemoveValue``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_reverse(collection: Any, **fields: Any) -> None:
    """Reverses the elements of an existing array in place.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Array, operation ``Reverse``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_set(collection: Any, index: int, value: Any, **fields: Any) -> None:
    """Replaces the element at the given index without changing the array's length.

    :param collection: Source game array or dictionary, depending on the operation.
    :param index: Zero-based item index.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Array, operation ``Set``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_shuffle(collection: Any, **fields: Any) -> None:
    """Shuffles the elements of an existing array in place.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Array, operation ``Shuffle``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_slice(collection: Any, start: Any, count: int, **fields: Any) -> list[Any]:
    """Creates a new array with the requested number of elements starting at the given index.

    :param collection: Source game array or dictionary, depending on the operation.
    :param start: Zero-based start index.
    :param count: Number of items or characters.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Array, operation ``Slice``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def array_sort(collection: Any, **fields: Any) -> None:
    """Sorts the elements of an existing array using Gunsaw's ordering.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Array, operation ``Sort``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def asin(value: Any, **fields: Any) -> Any:
    """Computes the arcsine of the argument in radians.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Asin``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def atan(value: Any, **fields: Any) -> Any:
    """Computes the arctangent of the argument in radians.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Atan``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def atan2(y: Any, x: Any, **fields: Any) -> float:
    """Computes the angle in radians from y and x, accounting for the quadrant.

    :param y: Vertical component.
    :param x: Horizontal component.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Math, operation ``Atan2``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def boolean_to_signal(active: Any, signal: int, **fields: Any) -> None:
    """Sends a Boolean state to a legacy logic channel.

    :param active: Boolean signal state.
    :param signal: Nonnegative legacy signal ID.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Boolean To Signal.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
    """
    ...
def call(name: str, *args: Any) -> None:
    """Calls a declared game function by name.

    :param name: Function name.
    :param args: Arguments in declaration order.

    Gunsaw prop — Call Function.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#functions>`_
    """
    ...
def cancel_execution(execution: ExecutionRef, **fields: Any) -> None:
    """Cancels the active execution context referenced by an ExecutionRef.

    :param execution: ExecutionRef for the execution context.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Cancel Execution.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def ceil(value: Any, **fields: Any) -> Any:
    """Rounds a number up to a whole-number value.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Ceil``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def clamp(value: Any, minimum: Any, maximum: Any, **fields: Any) -> Any:
    """Clamps a value to the specified interval.

    :param value: Value read or written by the operation.
    :param minimum: Lower bound.
    :param maximum: Upper bound. It must be at least the lower bound.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Clamp``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color(red: Any, green: Any, blue: Any, **fields: Any) -> Color:
    """Creates a color from red, green, and blue channels with alpha set to 1.

    :param red: Red channel in the range 0–1.
    :param green: Green channel in the range 0–1.
    :param blue: Blue channel in the range 0–1.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Color, operation ``Compose``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_get_alpha(color: Color, **fields: Any) -> float:
    """Reads the Alpha channel of the color.

    :param color: Source RGBA color.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Color, operation ``GetAlpha``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_get_blue(color: Color, **fields: Any) -> float:
    """Reads the Blue channel of the color.

    :param color: Source RGBA color.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Color, operation ``GetBlue``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_get_green(color: Color, **fields: Any) -> float:
    """Reads the Green channel of the color.

    :param color: Source RGBA color.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Color, operation ``GetGreen``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_get_red(color: Color, **fields: Any) -> float:
    """Reads the Red channel of the color.

    :param color: Source RGBA color.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Color, operation ``GetRed``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_lerp(a: Any, b: Any, fraction: Any, **fields: Any) -> Color:
    """Blends two colors, clamping the interpolation factor to 0–1.

    :param a: First operand.
    :param b: Second operand.
    :param fraction: Interpolation factor.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Color, operation ``Lerp``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_with_alpha(color: Color, value: Any, **fields: Any) -> Color:
    """Creates a color with a new Alpha channel value in the range 0–1.

    :param color: Source RGBA color.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Color, operation ``WithAlpha``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_with_blue(color: Color, value: Any, **fields: Any) -> Color:
    """Creates a color with a new Blue channel value in the range 0–1.

    :param color: Source RGBA color.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Color, operation ``WithBlue``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_with_green(color: Color, value: Any, **fields: Any) -> Color:
    """Creates a color with a new Green channel value in the range 0–1.

    :param color: Source RGBA color.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Color, operation ``WithGreen``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def color_with_red(color: Color, value: Any, **fields: Any) -> Color:
    """Creates a color with a new Red channel value in the range 0–1.

    :param color: Source RGBA color.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Color, operation ``WithRed``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def compare_and_set(variable: Any, expected: Any, replacement: Any) -> bool:
    """Writes a new value only if the current value matches the expected one.

    :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.
    :param expected: Value to compare atomically with the current value.
    :param replacement: Value to write if the comparison matches.
    :returns: True if the comparison matched and the value was written.

    Both expected and replacement must have the same game type as the variable.

    Gunsaw prop — Modify Variable, operation ``CompareExchange``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def concat(left: str, right: str) -> str:
    """Concatenates two strings.

    :param left: Initial string.
    :param right: String to append.
    :returns: Combined string.

    Gunsaw prop — String, operation ``Concat``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['PlayerRef'], **fields: Any) -> PlayerRef:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['NpcRef'], **fields: Any) -> NpcRef:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['EntityRef'], **fields: Any) -> EntityRef:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: EntityRef for the newly created object.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['PropRef'], **fields: Any) -> PropRef:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Vector2'], **fields: Any) -> Vector2:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Color'], **fields: Any) -> Color:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['ExecutionRef'], **fields: Any) -> ExecutionRef:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Reference to the current execution context.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Integer'], **fields: Any) -> int:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Float'], **fields: Any) -> float:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Boolean'], **fields: Any) -> bool:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['String'], **fields: Any) -> str:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: String.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Array'], **fields: Any) -> list[Any]:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Dictionary'], **fields: Any) -> dict[Any, Any]:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game dictionary.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Literal['Null'], **fields: Any) -> None:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def constant(value: Any, type: Any, **fields: Any) -> Any:
    """Creates a constant of the specified game type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Constant.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def contains_text(text: str, value: str) -> bool:
    """Checks whether a string contains a substring.

    :param text: Input string.
    :param value: Substring to find.
    :returns: True if the substring is present.

    Gunsaw prop — String, operation ``Contains``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['PlayerRef'], **fields: Any) -> PlayerRef:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['NpcRef'], **fields: Any) -> NpcRef:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['EntityRef'], **fields: Any) -> EntityRef:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: EntityRef for the newly created object.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['PropRef'], **fields: Any) -> PropRef:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Vector2'], **fields: Any) -> Vector2:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Color'], **fields: Any) -> Color:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game RGBA color.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['ExecutionRef'], **fields: Any) -> ExecutionRef:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Reference to the current execution context.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Integer'], **fields: Any) -> int:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Float'], **fields: Any) -> float:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Boolean'], **fields: Any) -> bool:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['String'], **fields: Any) -> str:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: String.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Array'], **fields: Any) -> list[Any]:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Dictionary'], **fields: Any) -> dict[Any, Any]:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game dictionary.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Literal['Null'], **fields: Any) -> None:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
@overload
def convert(value: Any, type: Any, **fields: Any) -> Any:
    """Converts a value to a compatible Gunsaw type.

    :param value: Value read or written by the operation.
    :param type: Gunsaw type name or the corresponding Python type.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Convert.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def cos(value: Any, **fields: Any) -> Any:
    """Computes the cosine of an angle in radians.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Cos``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def current_execution(**fields: Any) -> ExecutionRef:
    """Gets a reference to the current game execution context.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Reference to the current execution context.

    Gunsaw prop — Get Execution.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def debug(value: Any) -> None:
    """Writes a value to the log and debug screen.

    :param value: Value to display.

    Gunsaw prop — Debug, operation ``Value``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
    """
    ...
def debug_context(**fields: Any) -> None:
    """Logs information about the current execution context.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Debug, operation ``Context``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
    """
    ...
def debug_format(value: Any, format: str, **fields: Any) -> None:
    """Logs a value using the specified format.

    :param value: Value read or written by the operation.
    :param format: Format used to log the value.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Debug, operation ``Format``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
    """
    ...
def debug_variables(**fields: Any) -> None:
    """Logs the current variable values.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Debug, operation ``Variables``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#debugging>`_
    """
    ...
def delta_time(**fields: Any) -> float:
    """Reads the duration of the current logic tick in seconds.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Get Delta Time.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def detector_count(detector: int, **fields: Any) -> int:
    """Reads the number of players or objects inside the detector.

    :param detector: Nonnegative detector ID in the map.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Detector State, operation ``Count``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#detectors>`_
    """
    ...
def detector_occupied(detector: int, **fields: Any) -> bool:
    """Checks whether at least one target is inside the detector.

    :param detector: Nonnegative detector ID in the map.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Detector State, operation ``IsOccupied``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#detectors>`_
    """
    ...
def dict_clear(collection: Any, **fields: Any) -> None:
    """Removes all key-value pairs from an existing dictionary.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Dictionary, operation ``Clear``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_contains_key(collection: Any, key: Any, **fields: Any) -> bool:
    """Checks whether the dictionary contains a key.

    :param collection: Source game array or dictionary, depending on the operation.
    :param key: Entry key.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Dictionary, operation ``ContainsKey``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_copy(collection: Any, **fields: Any) -> dict[Any, Any]:
    """Creates a new dictionary with the source dictionary's current entries.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game dictionary.

    Gunsaw prop — Dictionary, operation ``Copy``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_count(collection: Any, **fields: Any) -> int:
    """Returns the number of entries.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Dictionary, operation ``Count``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_create(**fields: Any) -> dict[Any, Any]:
    """Creates an empty game dictionary.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game dictionary.

    Gunsaw prop — Dictionary, operation ``Create``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_get(collection: Any, key: Any, **fields: Any) -> Any:
    """Reads the value for a key. A missing key raises an error.

    :param collection: Source game array or dictionary, depending on the operation.
    :param key: Entry key.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Dictionary, operation ``Get``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_get_or_default(collection: Any, key: Any, default: Any = ..., **fields: Any) -> Any:
    """Reads the value for a key or returns the supplied default.

    :param collection: Source game array or dictionary, depending on the operation.
    :param key: Entry key.
    :param default: Value to return when the key is absent.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value for the key, or default if the entry is absent.

    Gunsaw prop — Dictionary, operation ``GetOrDefault``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_keys(collection: Any, **fields: Any) -> list[Any]:
    """Creates an array of the dictionary's current keys.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Dictionary, operation ``Keys``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_remove(collection: Any, key: Any, **fields: Any) -> bool:
    """Removes the entry for a key and reports whether it was found.

    :param collection: Source game array or dictionary, depending on the operation.
    :param key: Entry key.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Dictionary, operation ``Remove``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_set(collection: Any, key: Any, value: Any, **fields: Any) -> None:
    """Adds a key-value pair or replaces the value for an existing key.

    :param collection: Source game array or dictionary, depending on the operation.
    :param key: Entry key.
    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Dictionary, operation ``Set``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def dict_values(collection: Any, **fields: Any) -> list[Any]:
    """Creates an array of the dictionary's current values.

    :param collection: Source game array or dictionary, depending on the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Dictionary, operation ``Values``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
    """
    ...
def emit(event: str, *values: Any) -> None:
    """Emits a custom map event.

    :param event: Custom event name.
    :param values: Positional arguments for the event handler.

    Gunsaw prop — Emit Event.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#custom-events>`_
    """
    ...
def emit_signal(signal: int) -> None:
    """Sends a pulse to a legacy logic channel.

    :param signal: Nonnegative legacy signal ID.

    Gunsaw prop — Emit Signal.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
    """
    ...
def ends_with(text: str, suffix: str) -> bool:
    """Checks the end of a string.

    :param text: Input string.
    :param suffix: Suffix to look for.
    :returns: True if the string ends with the suffix.

    Gunsaw prop — String, operation ``EndsWith``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def entity_clone(entity: EntityRef, position: Vector2, *, on_error: Callable[[], None] = ..., **fields: Any) -> EntityRef:
    """Clones an object at the given position and returns a reference to the copy.

    :param entity: Reference to the object to copy.
    :param position: Point in world coordinates.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: EntityRef for the newly created object.

    Gunsaw prop — Entity Action, operation ``Clone``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
    """
    ...
def entity_spawn(template: EntityTemplate | int, position: Vector2, *, on_error: Callable[[], None] = ..., **fields: Any) -> EntityRef:
    """Creates an object from a declared template and returns its reference.

    :param template: Template from ``game.entity_template(...)`` or its numeric ID.
    :param position: Point in world coordinates.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: EntityRef for the newly created object.

    Gunsaw prop — Entity Action, operation ``Spawn``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
    """
    ...
def event_cancel(**fields: Any) -> None:
    """Cancels the current Before event.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Use in a before.* event handler.

    Gunsaw prop — Event Control, operation ``Cancel``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
    """
    ...
def event_set_amount(amount: Any, **fields: Any) -> None:
    """Replaces the damage amount in a before.damage handler.

    :param amount: Quantity in the units used by the action.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Use in a before.* event handler.

    Gunsaw prop — Event Control, operation ``SetAmount``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
    """
    ...
def event_set_position(position: Vector2, **fields: Any) -> None:
    """Replaces the spawn position in a before.respawn handler.

    :param position: Point in world coordinates.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Use in a before.* event handler.

    Gunsaw prop — Event Control, operation ``SetPosition``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
    """
    ...
def execution_to_signal(signal: int, **fields: Any) -> None:
    """Sends a legacy signal pulse when the execution chain reaches this prop.

    :param signal: Nonnegative legacy signal ID.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Execution To Signal.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
    """
    ...
def filter_owned_by(collection: Any, player: PlayerRef, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
    """Keeps only objects owned by the specified player.

    :param collection: Source game array or dictionary, depending on the operation.
    :param player: PlayerRef for the player.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Filter, operation ``OwnedBy``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def filter_state(collection: Any, state: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
    """Keeps only objects in the specified state.

    :param collection: Source game array or dictionary, depending on the operation.
    :param state: State to filter targets by.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Filter, operation ``State``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def filter_tag(collection: Any, tag: str, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
    """Keeps only objects with the specified tag.

    :param collection: Source game array or dictionary, depending on the operation.
    :param tag: Object tag.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Filter, operation ``Tag``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def filter_team(collection: Any, team: str, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
    """Keeps only objects on the specified team.

    :param collection: Source game array or dictionary, depending on the operation.
    :param team: Team name.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Filter, operation ``Team``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def filter_type(collection: Any, type: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
    """Keeps only objects of the specified type.

    :param collection: Source game array or dictionary, depending on the operation.
    :param type: Game type to filter targets by.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Filter, operation ``Type``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def filter_within_box(collection: Any, center: Vector2, size: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
    """Keeps only objects within the specified rectangle.

    :param collection: Source game array or dictionary, depending on the operation.
    :param center: Center of the area in world coordinates.
    :param size: Rectangle dimensions in world units.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Filter, operation ``WithinBox``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def filter_within_radius(collection: Any, center: Vector2, radius: Any, *, on_error: Callable[[], None] = ..., **fields: Any) -> list[Any]:
    """Keeps only objects within the specified radius.

    :param collection: Source game array or dictionary, depending on the operation.
    :param center: Center of the area in world coordinates.
    :param radius: Circle radius in world units.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Filter, operation ``WithinRadius``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def floor(value: Any, **fields: Any) -> Any:
    """Rounds a number down to a whole-number value.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Floor``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def format_text(pattern: str, values: Any) -> str:
    """Substitutes values into a format string.

    :param pattern: Format string with positional placeholders such as ``{0}`` and ``{1}``.
    :param values: Values for the positional placeholders.
    :returns: Formatted string.

    Gunsaw prop — String, operation ``Format``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def game_time(**fields: Any) -> float:
    """Reads the current map's game time in seconds.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Get Game Time.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def get_delta_time(**fields: Any) -> float:
    """Reads the duration of the current logic tick in seconds.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Get Delta Time.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def get_game_time(**fields: Any) -> float:
    """Reads the current map's game time in seconds.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Get Game Time.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def get_property(target: Any, property: str, **fields: Any) -> Any:
    """Reads a property of a player, NPC, entity, or prop.

    :param target: Game reference to the target. Accepted types depend on the operation.
    :param property: Property name from the Game Property list.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Game Property.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
    """
    ...
def get_tick(**fields: Any) -> int:
    """Reads the current logic tick number.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Get Tick.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def is_valid(reference: Any, **fields: Any) -> bool:
    """Checks whether a game reference points to a valid target.

    :param reference: Game reference to validate.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Is Valid.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
    """
    ...
def lerp(a: Any, b: Any, fraction: Any, **fields: Any) -> float:
    """Interpolates linearly between two numbers.

    :param a: First operand.
    :param b: Second operand.
    :param fraction: Interpolation factor.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Math, operation ``Lerp``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def max(a: Any, b: Any, **fields: Any) -> Any:
    """Returns the larger of two numbers.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Max``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def min(a: Any, b: Any, **fields: Any) -> Any:
    """Returns the smaller of two numbers.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Min``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def nand(a: Any, b: Any, **fields: Any) -> bool:
    """Returns False only when both arguments are true.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Boolean, operation ``Nand``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def nor(a: Any, b: Any, **fields: Any) -> bool:
    """Returns True only when both arguments are false.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Boolean, operation ``Nor``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def npc_position(npc: NpcRef | EntityRef, position: Vector2, *, on_error: Callable[[], None] = ..., **fields: Any) -> None:
    """Sets the position in world coordinates.

    :param npc: NpcRef or EntityRef for the NPC body.
    :param position: Point in world coordinates.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Set Property, operation ``Position``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
    """
    ...
def overlap(center: Vector2, area: Any, layers: Any = ..., **fields: Any) -> list[Any]:
    """Returns objects within a circle or rectangle, subject to the layer mask.

    :param center: Center of the area in world coordinates.
    :param area: Circle radius or Vector2 containing the dimensions of a rectangle.
    :param layers: Integer Unity layer mask. Use an empty string for the default mask.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Overlap.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_alive_players(**fields: Any) -> list[PlayerRef]:
    """Collects references to players who are alive.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of PlayerRef values.

    Gunsaw prop — Query Players, operation ``AlivePlayers``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_all_entities(**fields: Any) -> list[EntityRef]:
    """Collects references to objects in the current scene.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of EntityRef values.

    Gunsaw prop — Query Entities and Props, operation ``AllEntities``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_all_players(**fields: Any) -> list[PlayerRef]:
    """Collects references to all players in the session.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of PlayerRef values.

    Gunsaw prop — Query Players, operation ``AllPlayers``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_entities(**fields: Any) -> list[EntityRef]:
    """Collects references to objects in the current scene.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of EntityRef values.

    Gunsaw prop — Query Entities and Props, operation ``AllEntities``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_entities_by_tag(tag: str, **fields: Any) -> list[EntityRef]:
    """Collects objects with the specified tag.

    :param tag: Object tag.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of EntityRef values.

    Gunsaw prop — Query Entities and Props, operation ``EntitiesByTag``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_entities_by_type(type: Any, **fields: Any) -> list[EntityRef]:
    """Collects objects of the specified type.

    :param type: Game type of the objects to find.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of EntityRef values.

    Gunsaw prop — Query Entities and Props, operation ``EntitiesByType``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_entities_in_area(center: Vector2, area: Any, **fields: Any) -> list[Any]:
    """Collects objects within a circle or rectangle.

    :param center: Center of the area in world coordinates.
    :param area: Circle radius or Vector2 containing the dimensions of a rectangle.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of game references to matching targets.

    Gunsaw prop — Query Entities and Props, operation ``EntitiesInArea``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_inventory(player: PlayerRef, **fields: Any) -> list[Any]:
    """Reads an array of the player's items and equipment.

    :param player: PlayerRef for the player.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — Query Inventory.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_npc_by_uid(uid: str, **fields: Any) -> list[NpcRef]:
    """Finds NPCs by map UID and returns an array of matches.

    :param uid: Persistent UID of the map object.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of NpcRef values.

    Gunsaw prop — Query Entities and Props, operation ``NpcByUID``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_npcs(**fields: Any) -> list[NpcRef]:
    """Collects references to NPCs in the current scene.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of NpcRef values.

    Gunsaw prop — Query NPCs.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_players(**fields: Any) -> list[PlayerRef]:
    """Collects references to all players in the session.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of PlayerRef values.

    Gunsaw prop — Query Players, operation ``AllPlayers``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_players_in_team(team: str, **fields: Any) -> list[PlayerRef]:
    """Collects references to players on the specified team.

    :param team: Team name.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of PlayerRef values.

    Gunsaw prop — Query Players, operation ``PlayersInTeam``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_props_by_tag(tag: str, **fields: Any) -> list[PropRef]:
    """Collects references to props with the specified tag.

    :param tag: Object tag.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of PropRef values.

    Gunsaw prop — Query Entities and Props, operation ``PropsByTag``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_props_by_type(type: Any, **fields: Any) -> list[PropRef]:
    """Collects references to props of the specified type.

    :param type: Map prop type to find.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of PropRef values.

    Gunsaw prop — Query Entities and Props, operation ``PropsByType``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def query_props_by_uid(uid: str, **fields: Any) -> list[PropRef]:
    """Finds props by UID and returns an array of matches.

    :param uid: Persistent UID of the map object.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Array of PropRef values.

    Gunsaw prop — Query Entities and Props, operation ``PropsByUID``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def random_float(minimum: Any, maximum: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> float:
    """Generates a random floating-point number. If the bounds are equal, returns that bound.

    :param minimum: Lower bound.
    :param maximum: Upper bound. It must be at least the lower bound.
    :param seed: Integer seed. None uses the map's shared random number generator.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Random, operation ``Float``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def random_int(minimum: Any, maximum: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> int:
    """Generates a random integer with both bounds inclusive.

    :param minimum: Lower bound.
    :param maximum: Upper bound. It must be at least the lower bound.
    :param seed: Integer seed. None uses the map's shared random number generator.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Random, operation ``Integer``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def random_integer(minimum: Any, maximum: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> int:
    """Generates a random integer with both bounds inclusive.

    :param minimum: Lower bound.
    :param maximum: Upper bound. It must be at least the lower bound.
    :param seed: Integer seed. None uses the map's shared random number generator.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Random, operation ``Integer``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def random_item(collection: Any, seed: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> Any:
    """Picks a random value from a nonempty collection.

    :param collection: Source game array or dictionary, depending on the operation.
    :param seed: Integer seed. None uses the map's shared random number generator.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Random, operation ``Item``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def raycast(origin: Vector2, direction: Vector2, distance: float, layers: int | str = ...) -> _RaycastHit:
    """Checks for the first collision along a ray.

    :param origin: Ray origin in world coordinates.
    :param direction: Direction vector. For angle-based operations, use the value specified by the method.
    :param distance: Maximum distance in world units.
    :param layers: Integer Unity layer mask. Use an empty string for the default mask.
    :returns: Result containing hit, entity, point, normal, and distance.

    Gunsaw prop — Raycast.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
    """
    ...
def read_signal(signal: int, **fields: Any) -> bool:
    """Reads the current Boolean state of a legacy signal.

    :param signal: Nonnegative legacy signal ID.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Read Signal.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
    """
    ...
def reset(variable: Any) -> None:
    """Resets a game variable to its initial value.

    :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.

    Gunsaw prop — Modify Variable, operation ``Reset``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def reset_round_variables(**fields: Any) -> None:
    """Restores Round-scoped variables to their initial values.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Reset Round Variables.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
    """
    ...
def reset_timer(timer: str) -> None:
    """Restarts a running timer or clears a stopped timer.

    :param timer: Name of the declared timer.

    Gunsaw prop — Timer, operation ``Reset``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def result_of(name: str) -> Any:
    """Reads the value output of a named step in an imported script.

    :param name: Name of the step that produced a value in the current context.
    :returns: Value from the step's output.

    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#values>`_
    """
    ...
def round(value: Any, **fields: Any) -> Any:
    """Rounds to the nearest whole-number value, choosing the even value on ties.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Round``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def round_has_result(**fields: Any) -> bool:
    """Checks whether the round has a result.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Round State, operation ``HasResult``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
    """
    ...
def round_is_active(**fields: Any) -> bool:
    """Checks whether a round is in progress.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Round State, operation ``IsActive``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
    """
    ...
def round_number(**fields: Any) -> int:
    """Reads the current round number.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Round State, operation ``Number``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
    """
    ...
def round_time_remaining(**fields: Any) -> float:
    """Reads the game seconds remaining in the round.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Round State, operation ``TimeRemaining``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
    """
    ...
def round_winner(**fields: Any) -> Any:
    """Reads the winner of the round, if there is one.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Round State, operation ``Winner``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
    """
    ...
def runtime(operand: str) -> Any:
    """Reads a special operand from the current prop's execution context.

    :param operand: Operand name recognized by the compiler and game.
    :returns: Value of the operand in the current context.

    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def say(speaker: str, message: str, *, seconds: float) -> None:
    """Displays a spoken line to players in an imported map scene.

    :param speaker: Speaker name.
    :param message: Message text.
    :param seconds: Display duration in seconds.

    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
    """
    ...
def sequence(*callbacks: Callable[[], None]) -> None:
    """Runs branches in the given order, waiting for each to finish.

    :param callbacks: Zero-argument game functions to run in order.

    Gunsaw prop — Sequence.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#control-flow>`_
    """
    ...
def set_max(variable: Any, value: Any) -> None:
    """Stores the larger of the current and supplied values.

    :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.
    :param value: Number to compare with the current value.

    Gunsaw prop — Modify Variable, operation ``Max``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def set_min(variable: Any, value: Any) -> None:
    """Stores the smaller of the current and supplied values.

    :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.
    :param value: Number to compare with the current value.

    Gunsaw prop — Modify Variable, operation ``Min``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def sign(value: Any, **fields: Any) -> Any:
    """Returns the sign as -1, 0, or 1.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Sign``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def signal_to_boolean(signal: int, **fields: Any) -> bool:
    """Reads the state of a legacy logic channel as a Boolean.

    :param signal: Nonnegative legacy signal ID.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Signal To Boolean.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#legacy-logic>`_
    """
    ...
def sin(value: Any, **fields: Any) -> Any:
    """Computes the sine of an angle in radians.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Sin``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def sleep(seconds: float) -> None:
    """Pauses the current chain for the specified game time.

    :param seconds: Duration from 0 to 86,400 game seconds.

    Gunsaw prop — Sleep.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def sqrt(value: Any, **fields: Any) -> float:
    """Computes the square root of a nonnegative number.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Math, operation ``SquareRoot``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def start_timer(timer: str) -> None:
    """Starts the timer from its full duration.

    :param timer: Name of the declared timer.

    Gunsaw prop — Timer, operation ``Start``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def starts_with(text: str, prefix: str) -> bool:
    """Checks the beginning of a string.

    :param text: Input string.
    :param prefix: Prefix to look for.
    :returns: True if the string starts with the prefix.

    Gunsaw prop — String, operation ``StartsWith``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def state_in(scope: str) -> dict[str, Any]:
    """Accesses game variables in an explicitly specified scope.

    :param scope: Storage scope. Use map, round, local, event, player, or entity.
    :returns: Variable namespace for the selected scope.

    Gunsaw prop — Variable.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def stop_timer(timer: str) -> None:
    """Stops the timer and preserves its remaining time.

    :param timer: Name of the declared timer.

    Gunsaw prop — Timer, operation ``Stop``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def tan(value: Any, **fields: Any) -> Any:
    """Computes the tangent of an angle in radians.

    :param value: Value read or written by the operation.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Value of the type specified by the selected operation.

    Gunsaw prop — Math, operation ``Tan``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def teleport_player(player: PlayerRef, position: Vector2, reset_velocity: Any = ..., *, on_error: Callable[[], None] = ..., **fields: Any) -> None:
    """Moves the player to the specified world position.

    :param player: PlayerRef for the player.
    :param position: Point in world coordinates.
    :param reset_velocity: If True, reset the player's velocity when teleporting.
    :param on_error: Game function with no parameters to call through the prop's error output.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Teleport Player.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
    """
    ...
def text_join(collection: Any, separator: str, **fields: Any) -> str:
    """Joins the strings in an array using the specified separator.

    :param collection: Array of strings to join.
    :param separator: String delimiter.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: String.

    Gunsaw prop — String, operation ``Join``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def text_length(text: str, **fields: Any) -> int:
    """Returns the string length in UTF-16 code units.

    :param text: Input string.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — String, operation ``Length``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def text_replace(text: str, search: str, replacement: Any, **fields: Any) -> str:
    """Replaces every occurrence of a nonempty substring.

    :param text: Input string.
    :param search: Substring to search for.
    :param replacement: Text to substitute for each match.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: String.

    Gunsaw prop — String, operation ``Replace``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def text_split(text: str, separator: str, **fields: Any) -> list[Any]:
    """Splits a string at a nonempty separator and returns an array of the pieces.

    :param text: Input string.
    :param separator: String delimiter.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game array.

    Gunsaw prop — String, operation ``Split``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def text_substring(text: str, start: Any, count: int, **fields: Any) -> str:
    """Reads a substring by start position and length.

    :param text: Input string.
    :param start: Zero-based start index.
    :param count: Number of items or characters.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: String.

    Gunsaw prop — String, operation ``Substring``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def tick(**fields: Any) -> int:
    """Reads the current logic tick number.

    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Integer.

    Gunsaw prop — Get Tick.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def timer_remaining(timer: str) -> float:
    """Reads the remaining time on the timer.

    :param timer: Name of the declared timer.
    :returns: Remaining time in game seconds.

    Gunsaw prop — Timer.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def toggle(variable: Any) -> None:
    """Inverts a Boolean game variable.

    :param variable: Declared game variable. Index an owner-scoped variable with its owner, for example ``score[player]``.

    Gunsaw prop — Modify Variable, operation ``Toggle``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#startup-and-variables>`_
    """
    ...
def vector(x: Any, y: Any, **fields: Any) -> Vector2:
    """Creates a Vector2 from x and y components.

    :param x: Horizontal component.
    :param y: Vertical component.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Compose``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_add(a: Any, b: Any, **fields: Any) -> Vector2:
    """Adds two vectors component by component.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Add``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_angle(a: Any, b: Any, **fields: Any) -> float:
    """Returns the signed angle between two vectors in radians.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Vector, operation ``Angle``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_distance(a: Any, b: Any, **fields: Any) -> float:
    """Returns the distance between two points.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Vector, operation ``Distance``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_divide(vector: Vector2, scalar: Any, **fields: Any) -> Vector2:
    """Divides both vector components by a nonzero number.

    :param vector: Source Vector2.
    :param scalar: Numeric factor.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Divide``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_dot(a: Any, b: Any, **fields: Any) -> float:
    """Computes the dot product of two vectors.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Vector, operation ``Dot``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_get_x(vector: Vector2, **fields: Any) -> float:
    """Reads the horizontal component of a Vector2.

    :param vector: Source Vector2.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Vector, operation ``GetX``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_get_y(vector: Vector2, **fields: Any) -> float:
    """Reads the vertical component of a Vector2.

    :param vector: Source Vector2.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Vector, operation ``GetY``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_length(vector: Vector2, **fields: Any) -> float:
    """Returns the vector's length.

    :param vector: Source Vector2.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Floating-point number.

    Gunsaw prop — Vector, operation ``Length``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_lerp(a: Any, b: Any, fraction: Any, **fields: Any) -> Vector2:
    """Interpolates linearly between two vectors component by component.

    :param a: First operand.
    :param b: Second operand.
    :param fraction: Interpolation factor.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Lerp``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_multiply(vector: Vector2, scalar: Any, **fields: Any) -> Vector2:
    """Multiplies both vector components by a number.

    :param vector: Source Vector2.
    :param scalar: Numeric factor.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Multiply``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_normalize(vector: Vector2, **fields: Any) -> Vector2:
    """Returns a unit vector in the same direction. A zero vector stays zero.

    :param vector: Source Vector2.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Normalize``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_rotate(vector: Vector2, radians: Any, **fields: Any) -> Vector2:
    """Rotates the vector by the specified angle in radians.

    :param vector: Source Vector2.
    :param radians: Angle in radians.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Rotate``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def vector_subtract(a: Any, b: Any, **fields: Any) -> Vector2:
    """Subtracts one vector from another component by component.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Game Vector2 value.

    Gunsaw prop — Vector, operation ``Subtract``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def wait_event(event: str, timeout: float = ..., *, on_timeout: Callable[[], None] = ...) -> None:
    """Pauses the chain until a custom event arrives or the timeout expires.

    :param event: Name of the custom event to wait for.
    :param timeout: Timeout from 0 to 86,400 game seconds.
    :param on_timeout: Game function with no parameters to call when the timeout expires.

    Gunsaw prop — Wait Event.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#custom-events>`_
    """
    ...
def wait_until(condition: Any, timeout: float, *, on_timeout: Callable[[], None] = ..., **fields: Any) -> None:
    """Pauses the current chain until the condition is true or the timeout expires.

    :param condition: Boolean condition. Wait operations reevaluate it on logic ticks.
    :param timeout: Timeout from 0 to 86,400 game seconds.
    :param on_timeout: Game function with no parameters to call when the timeout expires.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: No game value is returned.

    Gunsaw prop — Wait Until.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#time-and-execution>`_
    """
    ...
def xnor(a: Any, b: Any, **fields: Any) -> bool:
    """Returns True when the Boolean arguments are equal.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Boolean, operation ``Xnor``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...
def xor(a: Any, b: Any, **fields: Any) -> bool:
    """Returns True when exactly one argument is true.

    :param a: First operand.
    :param b: Second operand.
    :param fields: Extra keyword arguments or fields for the corresponding prop.
    :returns: Boolean value.

    Gunsaw prop — Boolean, operation ``Xor``.
    `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
    """
    ...

class _CompactOperations:
    def hud(self, widget: int) -> _Hud:
        """Selects a HUD element to operate on.

        :param widget: Nonnegative HUD element ID.
        :returns: Object with methods for controlling the selected element.

        Gunsaw prop — HUD.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound(self, sound: int) -> _Sound:
        """Selects a sound ID for playback and control.

        :param sound: Nonnegative sound source ID.
        :returns: Object with methods for controlling the selected sound.

        Gunsaw prop — Sound.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def effect(self, effect: int) -> _Effect:
        """Selects a particle effect ID to create or remove.

        :param effect: Nonnegative effect ID.
        :returns: Object with methods for controlling the selected effect.

        Gunsaw prop — Effect.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def message(self, message_id: int, /) -> _Message:
        """Selects a Message prop by its activation ID.

        :param message_id: Nonnegative literal activation ID.
        :returns: Message handle with a send method.

        The compiler reuses the matching Message prop or creates one on the first send.

        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def random_int(self, minimum: int, maximum: int, seed: int | None = ...) -> int:
        """Generates a random integer with both bounds inclusive.

        :param minimum: Lower bound.
        :param maximum: Upper bound. It must be at least the lower bound.
        :param seed: Integer seed. None uses the map's shared random number generator.
        :returns: Integer.

        Gunsaw prop — Random, operation ``Integer``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def query_npcs(self, **fields: Any) -> list[NpcRef]:
        """Collects references to NPCs in the current scene.

        :param fields: Extra keyword arguments or fields for the corresponding prop.
        :returns: Array of NpcRef values.

        Gunsaw prop — Query NPCs.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def array_clear(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes every element from an existing array.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Clear``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_contains(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Checks whether the array contains a value.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Contains``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_copy(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a new array containing the source array's current elements.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Copy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_create(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates an empty game array.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_get(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads an array element by its zero-based index.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Get``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_index_of(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Finds the first match and returns its index, or -1 if absent.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``IndexOf``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_insert(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Inserts an element at the given index and shifts subsequent elements.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Insert``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_length(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the number of elements in the array.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Length``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_pop(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes and returns the last element. An empty array raises an error.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Pop``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_push(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Appends an element to an existing array.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Push``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_remove_at(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes and returns the element at the given index.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``RemoveAt``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_remove_value(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes the first matching value and reports whether it was found.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``RemoveValue``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_reverse(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reverses the elements of an existing array in place.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Reverse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_set(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Replaces the element at the given index without changing the array's length.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Set``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_shuffle(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Shuffles the elements of an existing array in place.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Shuffle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_slice(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a new array with the requested number of elements starting at the given index.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Slice``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def array_sort(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sorts the elements of an existing array using Gunsaw's ordering.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Array, operation ``Sort``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def boolean_nand(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns False only when both arguments are true.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Boolean, operation ``Nand``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def boolean_nor(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns True only when both arguments are false.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Boolean, operation ``Nor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def boolean_xnor(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns True when the Boolean arguments are equal.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Boolean, operation ``Xnor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def boolean_xor(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns True when exactly one argument is true.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Boolean, operation ``Xor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def camera_follow_entity(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Makes the recipient's camera follow an object.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``FollowEntity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_reset(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the game camera to its normal controls.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``Reset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_set_position(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Moves the recipient's camera to a world position.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``SetPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_set_zoom(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the recipient's camera zoom.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``SetZoom``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_shake(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Shakes the camera for the specified duration.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``Shake``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_smooth_position(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Moves the recipient's camera smoothly to the specified position.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``SmoothPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_smooth_reset(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the camera smoothly to its normal controls.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``SmoothReset``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def camera_smooth_zoom(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes the recipient's camera zoom smoothly.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Camera, operation ``SmoothZoom``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def color_compose(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a color from red, green, and blue channels with alpha set to 1.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``Compose``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_alpha(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the Alpha channel of the color.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``GetAlpha``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_blue(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the Blue channel of the color.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``GetBlue``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_green(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the Green channel of the color.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``GetGreen``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_get_red(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the Red channel of the color.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``GetRed``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_lerp(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Blends two colors, clamping the interpolation factor to 0–1.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``Lerp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_alpha(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a color with a new Alpha channel value in the range 0–1.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``WithAlpha``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_blue(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a color with a new Blue channel value in the range 0–1.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``WithBlue``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_green(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a color with a new Green channel value in the range 0–1.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``WithGreen``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def color_with_red(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a color with a new Red channel value in the range 0–1.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Color, operation ``WithRed``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def compare_approximately_equal(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Compares two numbers using Gunsaw's absolute tolerance of 0.00001.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Compare, operation ``ApproximatelyEqual``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def dictionary_clear(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes all key-value pairs from an existing dictionary.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Clear``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_contains_key(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Checks whether the dictionary contains a key.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``ContainsKey``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_copy(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a new dictionary with the source dictionary's current entries.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Copy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_count(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the number of entries.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Count``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_create(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates an empty game dictionary.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_get(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the value for a key. A missing key raises an error.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Get``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_get_or_default(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the value for a key or returns the supplied default.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``GetOrDefault``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_keys(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates an array of the dictionary's current keys.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Keys``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_remove(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes the entry for a key and reports whether it was found.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Remove``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_set(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Adds a key-value pair or replaces the value for an existing key.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Set``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def dictionary_values(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates an array of the dictionary's current values.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Dictionary, operation ``Values``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#collections>`_
        """
        ...
    def effect_create(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Starts a supported particle effect at the specified position.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Effect, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def effect_destroy(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes a running effect by ID.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Effect, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def entity_activate(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Activates the game object.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_add_tag(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Adds a tag to the object.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``AddTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_clone(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Clones an object at the given position and returns a reference to the copy.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``template_or_entity`` — Reference to the target object. ``position`` — Point in world coordinates.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``Clone``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_damage(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reduces the target's health.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_deactivate(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Deactivates the game object.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``Deactivate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_destroy(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes an object created by the logic system.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_heal(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Restores the target's health.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_remove_tag(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes a tag from the object.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``RemoveTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def entity_spawn(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates an object from a declared template and returns its reference.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``template_or_entity`` — Template from ``game.entity_template(...)`` or its numeric ID. ``position`` — Point in world coordinates.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Entity Action, operation ``Spawn``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#creating-objects>`_
        """
        ...
    def event_cancel(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Cancels the current Before event.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Event Control, operation ``Cancel``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
        """
        ...
    def event_set_amount(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Replaces the damage amount in a before.damage handler.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Event Control, operation ``SetAmount``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
        """
        ...
    def event_set_position(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Replaces the spawn position in a before.respawn handler.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Event Control, operation ``SetPosition``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#before-events>`_
        """
        ...
    def filter_owned_by(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Keeps only objects owned by the specified player.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Filter, operation ``OwnedBy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_state(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Keeps only objects in the specified state.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Filter, operation ``State``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_tag(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Keeps only objects with the specified tag.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Filter, operation ``Tag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_team(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Keeps only objects on the specified team.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Filter, operation ``Team``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_type(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Keeps only objects of the specified type.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Filter, operation ``Type``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_within_box(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Keeps only objects within the specified rectangle.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Filter, operation ``WithinBox``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def filter_within_radius(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Keeps only objects within the specified radius.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Filter, operation ``WithinRadius``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def game_add_score(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Adds the specified amount to the target's score.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``AddScore``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_change_map(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Requests that the host load another map.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``ChangeMap``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_end_round(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Ends the current round under the map's rules.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``EndRound``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_reset_scores(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Resets the game scores.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``ResetScores``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_restart_level(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Restarts the current map.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``RestartLevel``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_restart_round(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Restarts the round.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``RestartRound``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_set_score(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the target's score.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``SetScore``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_set_winner(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the round result or declares a draw.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``SetWinner``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def game_start_round(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Starts a new round under the map's rules.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Game Action, operation ``StartRound``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def hud_close_ui(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Closes the custom user interface for the selected audience.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — HUD, operation ``Close UI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_create(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a HUD element with the specified ID and audience.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — HUD, operation ``Create``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_destroy(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes the HUD element with the specified ID.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — HUD, operation ``Destroy``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_hide(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Hides an existing HUD element.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — HUD, operation ``Hide``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_open_ui(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Opens the custom user interface for the selected audience.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — HUD, operation ``Open UI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_show(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Shows an existing HUD element.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — HUD, operation ``Show``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def hud_update(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Updates the content and appearance of an existing HUD element.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — HUD, operation ``Update``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def math_abs(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the absolute value of a number.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Abs``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_acos(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the arccosine of the argument in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Acos``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_asin(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the arcsine of the argument in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Asin``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_atan(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the arctangent of the argument in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Atan``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_atan2(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the angle in radians from y and x, accounting for the quadrant.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Atan2``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_ceil(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Rounds a number up to a whole-number value.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Ceil``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_clamp(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Clamps a value to the specified interval.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Clamp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_cos(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the cosine of an angle in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Cos``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_floor(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Rounds a number down to a whole-number value.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Floor``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_lerp(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Interpolates linearly between two numbers.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Lerp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_max(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the larger of two numbers.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Max``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_min(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the smaller of two numbers.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Min``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_round(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Rounds to the nearest whole-number value, choosing the even value on ties.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Round``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_sign(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the sign as -1, 0, or 1.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Sign``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_sin(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the sine of an angle in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Sin``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_square_root(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the square root of a nonnegative number.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``SquareRoot``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def math_tan(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the tangent of an angle in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Math, operation ``Tan``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def npc_clear_target(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Clears the NPC's target.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``ClearTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Locks the NPC's gaze on a world position and turns the NPC toward it.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``LookAt``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at_angle(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Locks the NPC's gaze at a world angle and turns the NPC toward it.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``LookAtAngle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at_angle_smooth(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Smoothly turns the NPC's gaze to a world angle and holds it there.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``LookAtAngleSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_at_smooth(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Smoothly turns the NPC's gaze toward a world position and keeps following it.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``LookAtSmooth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_look_unlock(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns control of the NPC's gaze and facing to its normal behavior.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``LookUnlock``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_move_to(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Moves the NPC toward a position using direct movement.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``MoveTo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_move_to_with_ai(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Moves the NPC toward a position using AI movement.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``MoveToWithAI``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_position(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the position in world coordinates.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def npc_set_aggression(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Enables or disables aggressive behavior for the NPC.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``SetAggression``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_ai_enabled(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Enables or disables the NPC's AI.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``SetAIEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_facing_direction(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the direction the NPC faces.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``SetFacingDirection``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_target(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the NPC's target.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``SetTarget``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_team(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes the NPC's team.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``SetTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_set_weapon(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes the NPC's weapon.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``SetWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def npc_stop_moving(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Stops the NPC's current movement command.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — NPC Action, operation ``StopMoving``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_apply_force(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Applies force to a physics body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Physics Action, operation ``ApplyForce``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_apply_impulse(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Applies an instantaneous impulse to a physics body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Physics Action, operation ``ApplyImpulse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_apply_torque(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Applies torque to a physics body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Physics Action, operation ``ApplyTorque``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_attach(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Attaches a physics body to the specified target.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Physics Action, operation ``Attach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_detach(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Detaches the physics body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Physics Action, operation ``Detach``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def physics_watch_collisions(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Enables or disables collision tracking for the body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Physics Action, operation ``WatchCollisions``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#physics-and-npcs>`_
        """
        ...
    def player_apply_impulse(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Applies an impulse to the player's body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``ApplyImpulse``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_change_species(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes the player's character species.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``ChangeSpecies``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_change_team(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Moves the player to another team.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``ChangeTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_clear_inventory(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Clears the player's inventory.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``ClearInventory``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_damage(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Deals damage to the specified player.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``Damage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_damage_body_part(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Deals damage to the specified body part.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``DamageBodyPart``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_equip_weapon(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Equips the specified weapon for the player.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``EquipWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_exit_vehicle(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Makes the player leave their vehicle.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``ExitVehicle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_force_release(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Makes the player release the object or character they are holding.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``ForceRelease``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_give_item(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Gives the player the specified quantity of items.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``GiveItem``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_give_weapon(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Gives the specified weapon to the player.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``GiveWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_heal(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Restores the player's health.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``Heal``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_kill(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Kills the specified player's character.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``Kill``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_remove_item(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes the specified quantity of items from the player.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``RemoveItem``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_remove_weapon(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Removes the specified weapon from the player's inventory.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``RemoveWeapon``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_respawn(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Respawns the player at the specified or default position.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``Respawn``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_restore_body(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Restores the player's character body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``RestoreBody``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_ammo(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the ammunition count for the specified weapon.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``SetAmmo``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_consciousness(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the character's conscious state.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``SetConsciousness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_health(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the player's health.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``SetHealth``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_lives(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the player's remaining lives.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``SetLives``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_loadout(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the player's loadout from an array.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``SetLoadout``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_modifier(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes a specific gameplay modifier for the player.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``SetModifier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def player_set_observer(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes the player's observer mode.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Player Action, operation ``SetObserver``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#player-actions>`_
        """
        ...
    def prop_activate(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sends an activation ID to the selected prop.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Prop Action, operation ``Activate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def prop_set_enabled(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Enables or disables the selected prop.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Prop Action, operation ``SetEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def prop_set_message(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Replaces the text on a prop that supports messages.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Prop Action, operation ``SetMessage``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def query_alive_players(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[PlayerRef]:
        """Collects references to players who are alive.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.
        :returns: Array of PlayerRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Players, operation ``AlivePlayers``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_all_entities(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Collects references to objects in the current scene.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.
        :returns: Array of EntityRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``AllEntities``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_entities_by_tag(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Collects objects with the specified tag.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Object tag.
        :returns: Array of EntityRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``EntitiesByTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_entities_by_type(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Collects objects of the specified type.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Game object type.
        :returns: Array of EntityRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``EntitiesByType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_entities_in_area(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Collects objects within a circle or rectangle.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Center of the area in world coordinates. ``arg2`` — Circle radius or Vector2 containing the dimensions of a rectangle.
        :returns: Array of game references to matching targets.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``EntitiesInArea``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_npc_by_uid(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[NpcRef]:
        """Finds NPCs by map UID and returns an array of matches.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Persistent UID of the map object.
        :returns: Array of NpcRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``NpcByUID``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_props_by_tag(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Collects references to props with the specified tag.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Object tag.
        :returns: Array of PropRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``PropsByTag``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_props_by_type(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Collects references to props of the specified type.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Map prop type.
        :returns: Array of PropRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``PropsByType``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_entities_props_by_uid(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Finds props by UID and returns an array of matches.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Persistent UID of the map object.
        :returns: Array of PropRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``PropsByUID``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_npc_by_uid(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[NpcRef]:
        """Finds NPCs by map UID and returns an array of matches.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Persistent UID of the map object.
        :returns: Array of NpcRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Entities and Props, operation ``NpcByUID``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_players(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[PlayerRef]:
        """Collects references to all players in the session.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.
        :returns: Array of PlayerRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Players, operation ``AllPlayers``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_players_alive_players(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[PlayerRef]:
        """Collects references to players who are alive.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.
        :returns: Array of PlayerRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Players, operation ``AlivePlayers``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_players_all_players(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[PlayerRef]:
        """Collects references to all players in the session.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.
        :returns: Array of PlayerRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Players, operation ``AllPlayers``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_players_in_team(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[PlayerRef]:
        """Collects references to players on the specified team.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``team`` — Team name.
        :returns: Array of PlayerRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Players, operation ``PlayersInTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def query_players_players_in_team(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> list[PlayerRef]:
        """Collects references to players on the specified team.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: ``arg1`` — Team name.
        :returns: Array of PlayerRef values.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Query Players, operation ``PlayersInTeam``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#finding-objects>`_
        """
        ...
    def random_float(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Generates a random floating-point number. If the bounds are equal, returns that bound.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Random, operation ``Float``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    @overload
    def random_integer(self, minimum: int, maximum: int, seed: int | None = ...) -> int:
        """Generates a random integer with both bounds inclusive.

        :param minimum: Lower bound.
        :param maximum: Upper bound. It must be at least the lower bound.
        :param seed: Integer seed. None uses the map's shared random number generator.
        :returns: Integer.

        Gunsaw prop — Random, operation ``Integer``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    @overload
    def random_integer(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Generates a random integer with both bounds inclusive.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Random, operation ``Integer``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def random_item(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Picks a random value from a nonempty collection.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Random, operation ``Item``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def round_end(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Ends the round.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Round Action, operation ``End``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_restart(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Restarts the round.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Round Action, operation ``Restart``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def round_start(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Starts the round.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Round Action, operation ``Start``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#game-modes-and-rules>`_
        """
        ...
    def set_angular_velocity(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the angular velocity.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``AngularVelocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_bounciness(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the bounce coefficient.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Bounciness``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_collision_enabled(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets whether collisions are enabled for the object.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``CollisionEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_color(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the object's color.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Color``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_damage_multiplier(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the outgoing damage multiplier.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``DamageMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_damage_received_multiplier(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the incoming damage multiplier.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``DamageReceivedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_enabled(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets whether the object is enabled.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Enabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_friction(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the friction coefficient.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Friction``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_gravity_multiplier(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the player's gravity multiplier.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``GravityMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_gravity_scale(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the gravity scale of the physics body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``GravityScale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_health(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the current health.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Health``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_input_enabled(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets whether player input is enabled.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``InputEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_invulnerable(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets whether the player is invulnerable.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Invulnerable``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_jump_multiplier(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the jump multiplier.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``JumpMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_mass(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the mass of the physics body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Mass``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_info_screen_text(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the text displayed by an Info Screen.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``InfoScreenText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_message_text(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the text of the message prop.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``MessageText``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_opacity(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the object's opacity.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Opacity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_physics_enabled(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets whether physics simulation is enabled for the body.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``PhysicsEnabled``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_position(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the position in world coordinates.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Position``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_rotation(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the rotation angle.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Rotation``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_scale(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the object's scale.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Scale``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_speed_multiplier(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the movement speed multiplier.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``SpeedMultiplier``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_velocity(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the linear velocity.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Velocity``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def set_visible(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Sets the object's visibility.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Set Property, operation ``Visible``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#reading-and-changing-properties>`_
        """
        ...
    def sound_play(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Starts playing a supported sound.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Sound, operation ``Play``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound_set_pitch(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes the pitch of the sound with the specified ID.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Sound, operation ``SetPitch``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound_set_volume(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Changes the volume of the sound with the specified ID.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Sound, operation ``SetVolume``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def sound_stop(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Stops the sound with the specified ID.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Sound, operation ``Stop``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#hud-and-presentation>`_
        """
        ...
    def string_join(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Joins the strings in an array using the specified separator.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — String, operation ``Join``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def string_length(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the string length in UTF-16 code units.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — String, operation ``Length``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def string_replace(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Replaces every occurrence of a nonempty substring.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — String, operation ``Replace``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def string_split(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Splits a string at a nonempty separator and returns an array of the pieces.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — String, operation ``Split``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def string_substring(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads a substring by start position and length.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — String, operation ``Substring``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_add(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Adds two vectors component by component.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Add``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_angle(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the signed angle between two vectors in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Angle``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_compose(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Creates a Vector2 from x and y components.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Compose``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_distance(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the distance between two points.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Distance``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_divide(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Divides both vector components by a nonzero number.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Divide``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_dot(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Computes the dot product of two vectors.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Dot``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_get_x(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the horizontal component of a Vector2.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``GetX``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_get_y(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Reads the vertical component of a Vector2.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``GetY``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_length(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns the vector's length.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Length``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_lerp(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Interpolates linearly between two vectors component by component.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Lerp``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_multiply(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Multiplies both vector components by a number.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Multiply``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_normalize(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Returns a unit vector in the same direction. A zero vector stays zero.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Normalize``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_rotate(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Rotates the vector by the specified angle in radians.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Rotate``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
    def vector_subtract(self, alias: str = ..., *, next_step: str | None = ..., otherwise: str | None = ..., **fields: Any) -> Any:
        """Subtracts one vector from another component by component.

        :param alias: Source node name when configuring the map. Inside @game.control, supply the fields directly.
        :param next_step: Name of the continuation route if the prop has that output.
        :param otherwise: Name of the alternate route if the prop has that output.
        :param fields: Keyword fields for the prop in the imported script.

        Availability in an imported script depends on the map layout.

        Gunsaw prop — Vector, operation ``Subtract``.
        `Gunsaw reference <https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod/wiki/Advanced-Logic-Props-EN#calculations-and-conditions>`_
        """
        ...
